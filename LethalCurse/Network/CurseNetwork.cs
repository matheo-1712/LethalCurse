using Unity.Collections;
using Unity.Netcode;

namespace LethalCurse.Network;

/// <summary>
/// Synchronisation via les "named messages" de Netcode : pas besoin de NetworkBehaviour ni de prefab.
/// L'hôte décide, puis envoie le résultat à tous les clients.
/// </summary>
internal static class CurseNetwork
{
    private const string ApplyMessage = "LethalCurse.Apply";
    private static CustomMessagingManager? _registeredOn;

    /// <summary>Enregistre le handler sur la session réseau en cours (appelé à chaque StartOfRound.Start).</summary>
    public static void Register()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.CustomMessagingManager == null || ReferenceEquals(_registeredOn, nm.CustomMessagingManager))
            return;

        nm.CustomMessagingManager.RegisterNamedMessageHandler(ApplyMessage, OnApplyReceived);
        _registeredOn = nm.CustomMessagingManager;
        Plugin.Log.LogDebug("Handler réseau enregistré.");
    }

    public static bool IsHost
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsServer;
        }
    }

    /// <summary>Côté hôte : applique localement puis envoie à tous les autres clients.</summary>
    public static void BroadcastApply(int playerIndex, int effectIndex, float duration)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer)
            return;

        CurseManager.Instance?.ReceiveApply(playerIndex, effectIndex, duration);

        using var writer = new FastBufferWriter(sizeof(int) * 2 + sizeof(float), Allocator.Temp);
        writer.WriteValueSafe(playerIndex);
        writer.WriteValueSafe(effectIndex);
        writer.WriteValueSafe(duration);

        foreach (var clientId in nm.ConnectedClientsIds)
        {
            if (clientId == NetworkManager.ServerClientId)
                continue;
            nm.CustomMessagingManager.SendNamedMessage(ApplyMessage, clientId, writer, NetworkDelivery.Reliable);
        }
    }

    private static void OnApplyReceived(ulong senderId, FastBufferReader reader)
    {
        if (senderId != NetworkManager.ServerClientId)
            return;

        reader.ReadValueSafe(out int playerIndex);
        reader.ReadValueSafe(out int effectIndex);
        reader.ReadValueSafe(out float duration);
        CurseManager.Instance?.ReceiveApply(playerIndex, effectIndex, duration);
    }
}
