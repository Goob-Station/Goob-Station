using Content.Goobstation.Shared.StationRadio.Components;
using Robust.Client.UserInterface;
using Robust.Shared.Audio.Components;

namespace Content.Client.StationRadio;

public sealed class StationRadioBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private StationRadioMenu? _menu;

    public StationRadioBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<StationRadioMenu>();

        _menu.OnPowerPressed += () =>
        {
            SendPredictedMessage(new StationRadioPowerPressedMessage());
        };

        _menu.SetVolume += args =>
        {
            SendPredictedMessage(new StationRadioVolumeChangedMessage(args));
        };

        Reload();
    }

    private void Reload()
    {
        if (_menu == null || !EntMan.TryGetComponent(Owner, out StationRadioReceiverComponent? radio))
            return;

        _menu.VolumeSlider.Value = radio.CurrentGain;
        _menu.PowerButton.Pressed = radio.Active;
        _menu.SetAudioStream(radio.SoundEntity);

        if (radio.CurrentSongData is not null)
            _menu.SetSelectedSongText(radio.CurrentSongData.SongName, radio.CurrentSongData.Artist);
        else
            _menu.SetSelectedSongText(null, null);
    }
}
