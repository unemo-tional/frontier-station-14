using Robust.Shared.Configuration;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._UNEON.Audio;

[CVarDefs]
public sealed class UneonAudioVolumes
{
    public static readonly CVarDef<float> Speech =
        CVarDef.Create("uneon.audio_speech", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> Announcements =
        CVarDef.Create("uneon.audio_announcements", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> Jukebox =
        CVarDef.Create("uneon.audio_jukebox", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);
}

[Serializable, NetSerializable]
public enum UneonAudioCategory : byte
{
    Speech,
    Announcements,
    Jukebox,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class UneonAudioVolumeComponent : Component
{
    [AutoNetworkedField]
    public UneonAudioCategory Category;

    // Listener-side bookkeeping. These fields are never replicated.
    public float UnscaledVolume;
    public float? LastAppliedVolume;
}
