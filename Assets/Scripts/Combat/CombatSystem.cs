using UnityEngine;

using System.Collections;

public class CombatSystem : MonoBehaviour

{

    public static CombatSystem Instance { get; private set; }

    [Tooltip("Seconds the red '!' shows over a unit before its attack of opportunity strikes.")]
    [SerializeField] private float aooAlertSeconds = 0.6f;

    private void Awake()

    {

        if(Instance != null && Instance != this)

        {

            Destroy(gameObject);

            return;

        }

        Instance = this;

    }

    /// <summary>An AREA skill aimed at a tile: pays, spends the action, and plays the whole strike (AreaSkillRunner).</summary>
    public void AreaAttack(Unit attacker, GridTile center, AbilityData ability, System.Action onComplete = null)
    {
        if (attacker == null || center == null || ability == null || !attacker.CanAct || !attacker.Pay(ability))
        {
            onComplete?.Invoke();
            return;
        }
        attacker.ActionUsed();
        StartCoroutine(AreaSkillRunner.Run(attacker, center, ability, onComplete));
    }

    public void Attack(Unit attacker, Unit target, System.Action onComplete = null, bool isSecondary = false, AbilityData ability = null)

    {

        if (!isSecondary && !CanAttack(attacker, target))

        {

            onComplete?.Invoke();

            return;

        }

        if (isSecondary)

        {

            if (attacker == null || target == null || !attacker.IsAlive || !target.IsAlive)

            {

                onComplete?.Invoke();

                return;

            }

        }

        bool isCrit, isMiss;

        int damage = CalculateDamage(attacker, target, out isCrit, out isMiss, isSecondary ? null : ability);
        bool execute = !isSecondary && FinishingBlow.TryExecute(attacker, target, ref damage, ref isCrit, ref isMiss);
        if (execute) ability = null;   // Finishing Blow: the Execute

        // A skill: the attacker pays AP/SP (and starts the cooldown) and the damage is scaled by the skill.
        if (ability != null && !isSecondary)
        {
            if (!attacker.Pay(ability))
            {
                Debug.LogWarning($"[CombatSystem] {attacker.name} can't pay for '{ability.GetDisplayName()}'.");
                onComplete?.Invoke();
                return;
            }

            // (the skill's Damage Multiplier is already in the damage: CombatResolver, per hit)
        }

        

        if (!isSecondary)

        {

            attacker.ActionUsed();

        }

        // multi-hit skills (AbilityData.Hits): the damage above is PER HIT (Damage Multiplier is per hit, as in the
        // class JSON: Twin Fang 0.8 x 2); one hit / crit roll for the whole attack
        int hits = ability != null && !isSecondary ? Mathf.Max(1, ability.Hits) : 1;
        // Finishing Blow: the Execute of a character with a finishing move - the mini cutscene instead of the attack
        FinisherData finisher = execute ? FinisherCutscene.For(attacker, target) : null;
        if (finisher != null) { StartCoroutine(FinisherRoutine(attacker, target, damage, finisher, onComplete)); return; }

        StartCoroutine(AttackRoutine(attacker, target, damage, isCrit, onComplete, isSecondary, ability, isMiss, hits));

    }

    private IEnumerator FinisherRoutine(Unit attacker, Unit target, int damage, FinisherData finisher, System.Action onComplete)
    {
        yield return FinisherCutscene.Play(attacker, target, finisher, () =>
        {
            target.TakeDamage(damage, true);
            BattleVoices.OnAttackLanded(attacker, target, true);
            BattleStats.RecordHit(attacker, target, damage, !target.IsAlive);
        });
        onComplete?.Invoke();
    }

    private IEnumerator AttackRoutine(Unit attacker, Unit target, int damage, bool isCrit, System.Action onComplete, bool isSecondary, AbilityData ability = null, bool isMiss = false, int hits = 1)

    {

        CombatPresentationController presentation = FindObjectOfType<CombatPresentationController>();

        // EXPERIMENT: a critical hit - the comic panel (page tear, the attacker's face, a sound word) before the blow
        if (isCrit && !isMiss && CritCutIn.Wants(attacker)) yield return CritCutIn.Play(attacker);

        // The Battlefloor stage only when the battle asks for it (Use Battlefloor) or a special skill does;
        // otherwise everything plays on the grid with the real units.
        bool useCombatStage = presentation != null && !isSecondary &&
                              (presentation.UseBattlefloor || (ability != null && ability.UseBattlefloor));

        if (useCombatStage)

        {

            // 1. Entra na visão de combate

            yield return presentation.EnterCombatViewRoutine(attacker, target);

            

            // 2. Animação no palco de batalha

            presentation.PrepareImpact(isCrit, ability);
            presentation.SetMiss(isMiss);           // a miss: the defender does not react

            // Corre ate o inimigo antes de atacar (se o ImpactProfile pedir).
            yield return presentation.ApproachRoutine();

            presentation.TriggerAttackerAnimation();

            // Se a animacao tem eventos OnHit, espera o PRIMEIRO golpe (o dano cai nele).
            // Se nao tem nenhum, espera 0.5s como antes.
            yield return presentation.WaitForFirstHitRoutine(0.5f);

            // 3. Aplica dano
            // (so cria um impacto padrao se a animacao NAO tem eventos OnHit)
            presentation.EnsureImpactPlayed();

            if (isMiss) { Unit.RaiseMiss(target); BattleVoices.OnDodged(target); }
            else
            {
                target.TakeDamage(damage, isCrit); BattleVoices.OnAttackLanded(attacker, target, isCrit);
                BattleStats.RecordHit(attacker, target, damage, !target.IsAlive);
                for (int h = 1; h < hits && target.IsAlive; h++) { target.TakeDamage(damage, isCrit); BattleStats.RecordHit(attacker, target, damage, !target.IsAlive); }   // the other hits
            }

            Debug.Log($"{attacker.Data.UnitName} attacked {target.Data.UnitName} for {damage} x{hits} damage no Palco de Batalha!");

            if (target.CurrentHP <= 0)

            {

                presentation.TriggerDefenderDeathAnimation();

            }

            // Espera a ultima animacao terminar de verdade (+ pausa configurada no
            // CombatPresentationController) antes de voltar ao grid tatico.
            yield return presentation.WaitForAnimationsRoutine();

            // 4. Retorna para o Grid

            yield return presentation.ExitCombatViewRoutine();

        }

        else if (presentation != null)
        {
            // --- On the grid (normal attacks, counters, attacks of opportunity) ---
            // A counter / opportunity attack happens out of its own turn: the Animator gate must let it attack.
            if (isSecondary) attacker.Visual?.ForceAnimatorBool("isActiveTurn", true);

            int landedHits = 0;
            yield return presentation.GridAttackRoutine(attacker, target, isCrit, isMiss, ability, () =>
            {
                landedHits++;
                if (isMiss) { Unit.RaiseMiss(target); BattleVoices.OnDodged(target); }
                else
                {
                    target.TakeDamage(damage, isCrit);                       // one damage number per hit
                    BattleStats.RecordHit(attacker, target, damage, !target.IsAlive);
                    if (landedHits == 1) BattleVoices.OnAttackLanded(attacker, target, isCrit);
                }
                Debug.Log($"{attacker.Data.UnitName} attacked {target.Data.UnitName} for {(isMiss ? "MISS" : damage.ToString())} on the grid (hit {landedHits}/{hits}, secondary: {isSecondary})");
            }, hits);

            if (isSecondary && attacker != null)
            {
                attacker.Visual?.ForceAnimatorBool("isActiveTurn", false);
                attacker.Visual?.ClearPendingTriggers();
            }
        }

        else

        {

            // --- Fallback (no presentation controller in the scene): Luta direto no Grid Tático ---

            if (attacker != null && target != null)

            {

                Vector3 dir = target.transform.position - attacker.transform.position;

                dir.y = 0f;

                if (dir.sqrMagnitude > 0.001f)

                    attacker.transform.rotation = Quaternion.LookRotation(dir.normalized);

            }

            // Força a liberação da animação no Animator (caso o Animator trave ataques fora do turno)

            if (isSecondary) attacker.Visual?.ForceAnimatorBool("isActiveTurn", true);

            if (attacker.Visual != null && target != null)
                attacker.Visual.AttackTarget = target.transform;

            attacker.Visual?.TriggerAttack();

            

            yield return new WaitForSeconds(0.5f);

            if (isMiss) { Unit.RaiseMiss(target); BattleVoices.OnDodged(target); }
            else { target.TakeDamage(damage, isCrit); BattleVoices.OnAttackLanded(attacker, target, isCrit); BattleStats.RecordHit(attacker, target, damage, !target.IsAlive); }

            Debug.Log($"{attacker.Data.UnitName} attacked {target.Data.UnitName} for {damage} damage no Grid! (Secondary: {isSecondary})");

            

            yield return new WaitForSeconds(1.5f);

            // Restaura o bloqueio e limpa triggers enfileirados que não rodaram

            if (isSecondary) 

            {

                attacker.Visual?.ForceAnimatorBool("isActiveTurn", false);

                attacker.Visual?.ClearPendingTriggers();

            }

        }

        // --- REGRAS DE CONTRA-ATAQUE ---

        if (!isSecondary && target.IsAlive)

        {

            int dist = Mathf.Abs(target.CurrentTile.X - attacker.CurrentTile.X) + Mathf.Abs(target.CurrentTile.Y - attacker.CurrentTile.Y);

            if (dist == 1 && !Elevation.MeleeBlocked(target.CurrentTile, attacker.CurrentTile)) // Apenas Melee (and not up / down a cliff) (the defender's facing does not matter: no attack-from-behind rule)
            {
                int roll = Random.Range(0, 100);

                if (roll < target.Data.EffectiveCounterChance)
                {
                    Debug.Log($"{target.Data.UnitName} VAI CONTRA-ATACAR!");

                    bool counterFinished = false;

                    Attack(target, attacker, () => counterFinished = true, true);

                    yield return new WaitUntil(() => counterFinished);
                }
            }

        }

        onComplete?.Invoke();

    }

    public IEnumerator ExecuteAoORoutine(Unit attacker, Unit target)

    {

        Debug.Log($"{attacker.Data.UnitName} executa ATAQUE DE OPORTUNIDADE em {target.Data.UnitName}!");

        // a red "!" over the striker, and a short beat so the player sees who is punishing the move
        StartCoroutine(AlertMark.Routine(attacker.transform, aooAlertSeconds + 0.8f));
        yield return new WaitForSeconds(aooAlertSeconds);

        bool finished = false;

        Attack(attacker, target, () => finished = true, true);

        yield return new WaitUntil(() => finished);

    }

    private bool CanAttack(Unit attacker, Unit target)

    {

        if(attacker == null || target == null)

            return false;

        if(!attacker.IsAlive)

            return false;

        if(!target.IsAlive)

            return false;

        if(!attacker.CanAct)

        {

            Debug.Log("Unit already acted");

            return false;

        }

        return true;

    }

        public int CalculateDamage(Unit attacker, Unit target)
    {
        bool ignored;
        return CalculateDamage(attacker, target, out ignored);
    }

    public int CalculateDamage(Unit attacker, Unit target, out bool isCritical)
    {
        bool miss;
        int dmg = CalculateDamage(attacker, target, out isCritical, out miss);
        return miss ? 0 : dmg;
    }

    // Hit roll (hit chance of the preview), then the damage drawn between the preview's min and max, then the crit.
    public int CalculateDamage(Unit attacker, Unit target, out bool isCritical, out bool isMiss, AbilityData ability = null)
    {
        // 1. Monta o contexto com o atacante e o alvo
        CombatContext context = new CombatContext(
            attacker,
            target,
            attacker.Data.Attack,
            target.Data.Defense,
            attacker.Data.Accuracy,
            target.Data.Avoid,
            attacker.Data.Crit
        ) { Ability = ability };   // a skill's hit / crit bonus (e.g. Aimed Shot)

        // 2. Roda o simulador que vai passar por todos os Facts e Evaluators (terreno, flanking, etc)
        CombatPrediction prediction = CombatSimulatorFactory.CreateStandard().Simulate(context);

        // 3. Acerto: errou = nenhum dano
        int hitRoll = Random.Range(0, 100);
        isMiss = hitRoll >= prediction.HitChance;
        if (isMiss)
        {
            isCritical = false;
            Debug.Log($"[CombatSystem] {attacker.Data.UnitName} ERROU {target.Data.UnitName} (acerto {prediction.HitChance}%, rolou {hitRoll}).");
            return 0;
        }

        // 4. Crítico
        int roll = Random.Range(0, 100);
        isCritical = (roll < prediction.CritChance);

        // 5. Dano sorteado dentro da faixa (atributos + arma)
        // (one hit's range: a skill's multiplier is already in it; a multi-hit skill deals this on each hit)
        int baseDamage = Random.Range(prediction.HitMinDamage, prediction.HitMaxDamage + 1);
        if (isCritical)
        {
            int critDamage = Mathf.RoundToInt(baseDamage * 1.5f);
            Debug.Log($"[CombatSystem] GOLPE CRÍTICO! {attacker.Data.UnitName} -> {target.Data.UnitName}! Dano base: {baseDamage} -> Crítico: {critDamage} (Chance: {prediction.CritChance}%, Roll: {roll})");
            return critDamage;
        }

        return baseDamage;
    }

}
