public enum AttackState
{
    None,
    SelectingTarget,
    PreviewingAttack,
    Executing           // the attack is playing: a repeated confirm must not attack (or end the turn) again
}