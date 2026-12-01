using Content.Shared._UNEON.Audio;
using Robust.Client.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;

namespace Content.Client._UNEON.Audio;

public sealed class UneonAudioVolumeSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly AudioSystem _audio = default!;

    public override void Initialize()
    {
        UpdatesBefore.Add(typeof(AudioSystem));
    }

    public override void FrameUpdate(float frameTime)
    {
        var query = AllEntityQuery<UneonAudioVolumeComponent>();
        while (query.MoveNext(out var uid, out var category))
        {
            ApplyVolume((uid, category));
        }
    }

    private void ApplyVolume(Entity<UneonAudioVolumeComponent> entity)
    {
        if (!TryComp<AudioComponent>(entity.Owner, out var audio))
            return;

        var gain = entity.Comp.Category switch
        {
            UneonAudioCategory.Speech => _cfg.GetCVar(UneonAudioVolumes.Speech),
            UneonAudioCategory.Announcements => _cfg.GetCVar(UneonAudioVolumes.Announcements),
            UneonAudioCategory.Jukebox => _cfg.GetCVar(UneonAudioVolumes.Jukebox),
            _ => 1f,
        };

        var currentVolume = audio.Params.Volume;
        if (entity.Comp.LastAppliedVolume != currentVolume)
            entity.Comp.UnscaledVolume = currentVolume;

        var multiplier = float.IsFinite(gain) ? Math.Clamp(gain, 0f, 1f) : 1f;
        var volume = entity.Comp.UnscaledVolume + SharedAudioSystem.GainToVolume(multiplier);
        entity.Comp.LastAppliedVolume = volume;
        if (currentVolume != volume)
            _audio.SetVolume(entity.Owner, volume, audio);
    }
}
