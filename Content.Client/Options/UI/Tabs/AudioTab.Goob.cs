using Content.Goobstation.Common.CCVar;
using Robust.Client.Audio;
using Robust.Shared;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class AudioTab
{
    private const string OpenAlSoftPrefix = "OpenAL Soft on ";

    private void AddGoobOptions()
    {
        Control.AddOptionPercentSlider(GoobCVars.EffectsVolume, SliderVolumeEffects);
        Control.AddOptionPercentSlider(GoobCVars.FootstepsVolume, SliderVolumeFootsteps);
        Control.AddOptionPercentSlider(GoobCVars.HandlingVolume, SliderVolumeHandling);
        Control.AddOptionPercentSlider(GoobCVars.CombatVolume, SliderVolumeCombat);
        Control.AddOptionPercentSlider(GoobCVars.VoiceVolume, SliderVolumeVoices);
        Control.AddOptionPercentSlider(GoobCVars.AnnouncementVolume, SliderVolumeAnnouncements);
        Control.AddOptionPercentSlider(GoobCVars.StationHumVolume, SliderVolumeStationHum);
        Control.AddOptionPercentSlider(GoobCVars.EnvironmentVolume, SliderVolumeEnvironment);
        Control.AddOptionPercentSlider(GoobCVars.EarRingVolume, SliderVolumeEarRing);
        Control.AddOptionPercentSlider(GoobCVars.HeartbeatVolume, SliderVolumeHeartbeat);

        Control.AddOptionDropDown(CVars.AudioDevice, DropDownAudioDevice, GetAudioDeviceOptions());
        Control.AddOptionCheckBox(CVars.AudioHrtf, HrtfCheckBox);
        Control.AddOptionCheckBox(CVars.AudioMuteUnfocused, MuteUnfocusedCheckBox);
        Control.AddOptionCheckBox(GoobCVars.SoundPropagation, SoundPropagationCheckBox);
        Control.AddOptionCheckBox(GoobCVars.RoomEcho, RoomEchoCheckBox);
    }

    private List<OptionDropDownCVar<string>.ValueOption> GetAudioDeviceOptions()
    {
        var options = new List<OptionDropDownCVar<string>.ValueOption>
        {
            new(string.Empty, Loc.GetString("ui-options-audio-device-default")),
        };

        foreach (var device in _audio.GetAudioDevices())
        {
            var label = device.StartsWith(OpenAlSoftPrefix, StringComparison.Ordinal)
                ? IAudioManager.ConvertAudioDeviceNameForDisplay(device)
                : device;
            options.Add(new(device, label));
        }

        return options;
    }
}
