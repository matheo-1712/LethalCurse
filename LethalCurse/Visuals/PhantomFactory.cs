using System.Collections.Generic;
using UnityEngine;

namespace LethalCurse.Visuals;

/// <summary>Crée des copies purement visuelles de monstres : sans logique, réseau, physique ni son.</summary>
internal static class PhantomFactory
{
    /// <summary>Monstres trop grands ou sans modèle visible, à ne plus tenter.</summary>
    private static readonly HashSet<GameObject> Rejected = new();

    private const float MaxHeight = 5f;

    /// <summary>Essaie plusieurs monstres au hasard jusqu'à en trouver un utilisable.</summary>
    public static GameObject? CreateRandom(IList<GameObject> prefabs, Vector3 position, Quaternion rotation) =>
        CreateRandom(prefabs, position, rotation, out _);

    public static GameObject? CreateRandom(IList<GameObject> prefabs, Vector3 position, Quaternion rotation, out GameObject? chosen, float minHeight = 0f)
    {
        chosen = null;
        for (var attempt = 0; attempt < 10 && prefabs.Count > 0; attempt++)
        {
            var prefab = prefabs[Random.Range(0, prefabs.Count)];
            if (Rejected.Contains(prefab))
                continue;
            var phantom = Create(prefab, position, rotation);
            if (phantom != null && minHeight > 0f && HeightOf(phantom) < minHeight)
            {
                Object.Destroy(phantom);
                continue;
            }
            if (phantom != null)
            {
                chosen = prefab;
                return phantom;
            }
        }
        return null;
    }

    public static GameObject? Create(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (Rejected.Contains(prefab))
            return null;

        var wasActive = prefab.activeSelf;
        prefab.SetActive(false);
        GameObject clone;
        try
        {
            clone = Object.Instantiate(prefab, position, rotation);
        }
        finally
        {
            prefab.SetActive(wasActive);
        }

        clone.name = "LethalCurse_Phantom";
        foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
            Object.DestroyImmediate(mb);
        foreach (var agent in clone.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
            Object.DestroyImmediate(agent);
        foreach (var col in clone.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(col);
        foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true))
            Object.DestroyImmediate(rb);
        foreach (var src in clone.GetComponentsInChildren<AudioSource>(true))
            Object.DestroyImmediate(src);
        foreach (var light in clone.GetComponentsInChildren<Light>(true))
            Object.DestroyImmediate(light);

        clone.SetActive(true);

        if (!LooksUsable(clone))
        {
            Plugin.Log.LogDebug($"Monstre écarté pour les illusions : {prefab.name}");
            Rejected.Add(prefab);
            Object.Destroy(clone);
            return null;
        }
        return clone;
    }

    /// <summary>
    /// Sans son IA, l'Animator d'un monstre reste au repos. On tente de le mettre en course
    /// en activant les paramètres qui ressemblent à du mouvement (meilleur effort, dépend du monstre).
    /// </summary>
    public static void TryAnimateRun(GameObject phantom, float speedMultiplier = 1.5f)
    {
        foreach (var animator in phantom.GetComponentsInChildren<Animator>())
        {
            if (animator.runtimeAnimatorController == null)
                continue;
            animator.speed = speedMultiplier;
            foreach (var param in animator.parameters)
            {
                var name = param.name.ToLowerInvariant();
                var isMove = name.Contains("walk") || name.Contains("run") || name.Contains("move")
                             || name.Contains("chas") || name.Contains("speed") || name.Contains("sprint");
                if (!isMove)
                    continue;
                switch (param.type)
                {
                    case AnimatorControllerParameterType.Bool:
                        animator.SetBool(param.nameHash, true);
                        break;
                    case AnimatorControllerParameterType.Float:
                        animator.SetFloat(param.nameHash, name.Contains("multiplier") ? 1.5f : 8f);
                        break;
                    case AnimatorControllerParameterType.Trigger:
                        animator.SetTrigger(param.nameHash);
                        break;
                }
            }
        }
    }

    private static bool LooksUsable(GameObject clone)
    {
        var height = HeightOf(clone);
        return height > 0.2f && height <= MaxHeight;
    }

    private static float HeightOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return 0f;
        var bounds = renderers[0].bounds;
        foreach (var r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds.size.y;
    }
}
