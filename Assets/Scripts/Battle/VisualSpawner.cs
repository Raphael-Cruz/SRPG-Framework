using System.Collections.Generic;
using UnityEngine;

public class VisualSpawner : MonoBehaviour
{
    private void Start()
    {
        // Se o GridManager ou UnitManager ainda não carregaram, a Unity vai resolver pela ordem de execução.
        // O ideal é chamar essa função a partir do BattleManager ou garantir que os managers carreguem antes.
        SpawnAllUnits();
    }

    static bool InRoster(UnitData d)
    {
        foreach (UnitData u in GameDatabase.Party) if (u == d) return true;
        return false;
    }

    // a character who fights alongside the party but is not a member and never joins (not Player side, not joinsLater)
    static bool IsGuest(UnitData d) => !d.joinsLater && !PartyJoin.IsPlayerSide(d) && !PartyJoin.IsLost(d);

    public void SpawnAllUnits()
    {
        // Procura todos os objetos na cena que têm o script SpawnPoint
        SpawnPoint[] spawnPoints = FindObjectsOfType<SpawnPoint>();

        if (spawnPoints.Length == 0)
        {
            Debug.LogWarning("Nenhum SpawnPoint encontrado na cena!");
        }

        foreach (SpawnPoint point in spawnPoints)
        {
            if (point.unitToSpawn == null)
            {
                Debug.LogWarning($"O SpawnPoint '{point.name}' não tem uma UnitData atribuída. Ignorando.", point.gameObject);
                continue;
            }

            // a hero spot of a party character who is not in the party now (never joined - e.g. Einer never freed -,
            // died for good, left) stays empty; hostages (captive) are placed anyway
            // A guest (e.g. Mads_Intro: an Ally who never joins) is never "in the party" and always fights where placed.
            if (point.isPlayer && !point.captive && InRoster(point.unitToSpawn) && !IsGuest(point.unitToSpawn) && !PartyJoin.InParty(point.unitToSpawn))
            {
                Debug.Log($"[Spawn] {point.unitToSpawn.name} is not in the party: '{point.name}' stays empty.", point.gameObject);
                continue;
            }

            // Descobre qual tile está debaixo daquele ponto
            GridTile tile = GridManager.Instance.GetTileFromWorldPosition(point.transform.position);

            if (tile == null)
            {
                Debug.LogError($"SpawnPoint '{point.name}' está fora dos limites do grid!", point.gameObject);
                continue;
            }

            if (!tile.IsWalkable)
            {
                Debug.LogError($"SpawnPoint '{point.name}' tentou nascer no Tile ({tile.X}, {tile.Y}) mas ele está bloqueado!", point.gameObject);
                continue;
            }

            // Invoca a unidade
            Unit unit = UnitManager.Instance.SpawnUnit(point.unitToSpawn, tile);

            if (unit != null)
            {
                point.SpawnedUnit = unit;
                // a party member placed on a hero spawn plays on the player's side, whatever side its prefab was made for
                // (e.g. Einer: an Ally guest in BattleMap2, a party member after it)
                if (point.isPlayer && !point.captive && unit.Data != null && unit.Data.joinsLater && PartyJoin.InParty(unit.Data))
                    unit.SetTeam(UnitTeam.Player);
                // Se sua UnitData ou classe Unit tiver a propriedade IsPlayerControlled, você pode forçar aqui
                // unit.IsPlayerControlled = point.isPlayer;

                // Registra na ordem de iniciativa (um refém só entra quando for libertado)
                if (point.captive) unit.SetCaptive(true);
                else InitiativeOrderSystem.Instance.Register(unit);
                
                // Rotaciona a unidade para olhar para onde a setinha (azul/vermelha) estava apontando no editor
                unit.transform.rotation = point.transform.rotation;

                Debug.Log($"Spawnou {unit.name} no Tile ({tile.X}, {tile.Y}) via Visual Spawner.");
            }
        }

        // Se quiser que a batalha comece automaticamente assim que terminar de spawnar:
        BattleManager.Instance.StartBattle();
    }
}
