using HarmonyLib;
using LethalCurse.Network;

namespace LethalCurse.Patches;

[HarmonyPatch(typeof(StartOfRound))]
internal static class StartOfRoundPatches
{
    /// <summary>Nouvelle partie chargée : on branche le réseau et on repart propre.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(nameof(StartOfRound.Start))]
    private static void OnStart()
    {
        CurseNetwork.Register();
        CurseManager.Instance?.ClearLocalEffect(silent: true);
    }

    /// <summary>Le vaisseau vient d'atterrir : début de la journée.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(nameof(StartOfRound.OnShipLandedMiscEvents))]
    private static void OnShipLanded() => CurseManager.Instance?.OnShipLanded();

    /// <summary>Le vaisseau repart : fin de la journée, on retire les effets.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(nameof(StartOfRound.ShipLeave))]
    private static void OnShipLeave() => CurseManager.Instance?.ClearLocalEffect(silent: false);
}
