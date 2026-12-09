using System.Collections.Generic;
using UnityEngine;

namespace LethalCurse.Visuals;

/// <summary>Liste des monstres du jeu (toutes les lunes), utilisée pour les illusions.</summary>
internal static class MonsterCatalog
{
    public static List<EnemyType> GetEnemyTypes()
    {
        var types = new HashSet<EnemyType>();
        var round = StartOfRound.Instance;
        if (round == null)
            return new List<EnemyType>();

        if (round.currentLevel != null)
            AddFrom(round.currentLevel, types);
        foreach (var level in round.levels)
            AddFrom(level, types);
        return new List<EnemyType>(types);
    }

    public static List<GameObject> GetPrefabs()
    {
        var prefabs = new List<GameObject>();
        foreach (var type in GetEnemyTypes())
            if (type.enemyPrefab != null && !prefabs.Contains(type.enemyPrefab))
                prefabs.Add(type.enemyPrefab);
        return prefabs;
    }

    private static void AddFrom(SelectableLevel level, HashSet<EnemyType> into)
    {
        foreach (var e in level.Enemies)
            if (e?.enemyType != null)
                into.Add(e.enemyType);
    }
}
