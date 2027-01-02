using Robust.Shared.Configuration;

namespace Content.Goobstation.Common.CCVar;

public sealed partial class GoobCVars
{
    public static readonly CVarDef<bool> SoundPropagation =
        CVarDef.Create("audio.propagation", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<bool> RoomEcho =
        CVarDef.Create("audio.room_echo", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> EffectsVolume =
        CVarDef.Create("audio.effects_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> FootstepsVolume =
        CVarDef.Create("audio.footsteps_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> HandlingVolume =
        CVarDef.Create("audio.handling_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> CombatVolume =
        CVarDef.Create("audio.combat_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> VoiceVolume =
        CVarDef.Create("audio.voice_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> AnnouncementVolume =
        CVarDef.Create("audio.announcement_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> StationHumVolume =
        CVarDef.Create("ambience.station_hum_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> EnvironmentVolume =
        CVarDef.Create("ambience.environment_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> EarRingVolume =
        CVarDef.Create("audio.ear_ring_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<float> HeartbeatVolume =
        CVarDef.Create("audio.heartbeat_volume", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
