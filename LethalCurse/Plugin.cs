using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using LethalCurse.Config;
using LethalCurse.Effects;
using UnityEngine;

namespace LethalCurse;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class Plugin : BaseUnityPlugin
{
    public static Plugin Instance { get; private set; } = null!;
    internal static ManualLogSource Log { get; private set; } = null!;
    internal static CurseConfig Cfg { get; private set; } = null!;

    private readonly Harmony _harmony = new(MyPluginInfo.PLUGIN_GUID);

    private void Awake()
    {
        Instance = this;
        Log = Logger;
        Cfg = new CurseConfig(Config);
        EffectRegistry.BindConfig(Config);

        _harmony.PatchAll(typeof(Plugin).Assembly);

        // Objet dédié : le GameObject de BepInEx peut être détruit par le jeu.
        var managerObject = new GameObject("LethalCurseManager") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<CurseManager>();

        Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} chargé avec {EffectRegistry.All.Count} effets. Que la malédiction commence !");
    }
}
