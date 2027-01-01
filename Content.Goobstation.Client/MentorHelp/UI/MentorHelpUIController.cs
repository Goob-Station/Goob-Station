using Content.Client.Gameplay;
using Content.Client.Lobby;
using Content.Client.Lobby.UI;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Chat;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.Goobstation.Client.PAI;
using Content.Goobstation.Common.CCVar;
using Content.Goobstation.Shared.PAI;
using Content.Shared.Chat;
using Content.Shared.Input;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Input.Binding;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.MentorHelp.UI;

public sealed partial class MentorHelpUIController : UIController,
    IOnSystemChanged<MentorHelpSystem>,
    IOnStateChanged<LobbyState>
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private MentorHelpSystem? _system;
    private MentorHelpWindow? _window;
    private SimpleRadialMenu? _hologramMenu;
    private BaseButton? _gameButton;
    private BaseButton? _lobbyButton;
    private bool _unread;

    public override void Initialize()
    {
        base.Initialize();

        var gameplay = UIManager.GetUIController<GameplayStateLoadController>();
        gameplay.OnScreenLoad += LoadGameButton;
        gameplay.OnScreenUnload += UnloadGameButton;
    }

    public void OnSystemLoaded(MentorHelpSystem system)
    {
        _system = system;
        system.Updated += OnUpdated;
        system.MessageReceived += OnMessageReceived;

        _input.SetInputCommand(ContentKeyFunctions.OpenMentorHelp,
            InputCmdHandler.FromDelegate(_ => ToggleWindow()));
    }

    public void OnSystemUnloaded(MentorHelpSystem system)
    {
        system.Updated -= OnUpdated;
        system.MessageReceived -= OnMessageReceived;
        _system = null;
        _unread = false;

        _input.SetInputCommand(ContentKeyFunctions.OpenMentorHelp, null);
        UIManager.GetUIController<ChatUIController>().SetExtraChannel(ChatSelectChannel.Mentor, false);
        _window?.Close();
    }

    public void OnStateEntered(LobbyState state)
    {
        UnloadLobbyButton();
        _lobbyButton = (UIManager.ActiveScreen as LobbyGui)?.MentorHelpButton;

        if (_lobbyButton != null)
            _lobbyButton.OnPressed += OnButtonPressed;

        UpdateButtons();
    }

    public void OnStateExited(LobbyState state)
    {
        UnloadLobbyButton();
    }

    public void ToggleWindow()
    {
        if (_window != null)
        {
            _window.Close();
            return;
        }

        if (_system == null)
            return;

        _window = UIManager.CreateWindow<MentorHelpWindow>();
        _window.MessageSent += _system.SendMessage;
        _window.ActionPressed += _system.SendAction;
        _window.HologramPressed += OpenHologramMenu;
        _window.OnClose += OnWindowClosed;
        _unread = false;

        UpdateHologramName();
        UpdateWindow();
        _window.OpenCentered();
        UpdateButtons();
    }

    private void OnWindowClosed()
    {
        _window = null;
        _hologramMenu?.Close();
        _hologramMenu = null;
        UpdateButtons();
    }

    private void OpenHologramMenu()
    {
        _hologramMenu?.Close();
        _hologramMenu = new SimpleRadialMenu();
        PaiChassisMenu.Open(_hologramMenu, _prototype, SelectHologram);
    }

    private void SelectHologram(ProtoId<PaiChassisPrototype> chassis)
    {
        _config.SetCVar(GoobCVars.MentorHologramChassis, chassis.Id);
        _config.SaveToFile();
        UpdateHologramName();
    }

    private void UpdateHologramName()
    {
        var id = _config.GetCVar(GoobCVars.MentorHologramChassis);
        if (!_prototype.TryIndex<PaiChassisPrototype>(id, out var chassis))
            chassis = _prototype.Index<PaiChassisPrototype>(GoobCVars.MentorHologramChassis.DefaultValue);

        _window?.SetHologramName(Loc.GetString(chassis.Name));
    }

    private void OnUpdated()
    {
        if (_system == null)
            return;

        UIManager.GetUIController<ChatUIController>()
            .SetExtraChannel(ChatSelectChannel.Mentor, _system.HasActiveTicket());

        UpdateWindow();
    }

    private void OnMessageReceived(int ticket)
    {
        if (_window != null)
            return;

        _unread = true;
        UpdateButtons();
    }

    private void UpdateWindow()
    {
        if (_system != null)
            _window?.UpdateState(_player.LocalUser, _system.CanMentor, _system.CanModerate, _system.Tickets);
    }

    private void LoadGameButton()
    {
        UnloadGameButton();
        _gameButton = UIManager.GetActiveUIWidgetOrNull<GameTopMenuBar>()?.MentorHelpButton;

        if (_gameButton != null)
            _gameButton.OnPressed += OnButtonPressed;

        UpdateButtons();
    }

    private void UnloadGameButton()
    {
        if (_gameButton != null)
            _gameButton.OnPressed -= OnButtonPressed;

        _gameButton = null;
    }

    private void UnloadLobbyButton()
    {
        if (_lobbyButton != null)
            _lobbyButton.OnPressed -= OnButtonPressed;

        _lobbyButton = null;
    }

    private void OnButtonPressed(BaseButton.ButtonEventArgs args)
    {
        ToggleWindow();
        UIManager.ClickSound();
    }

    private void UpdateButtons()
    {
        UpdateButton(_gameButton);
        UpdateButton(_lobbyButton);
    }

    private void UpdateButton(BaseButton? button)
    {
        if (button == null)
            return;

        button.Pressed = _window != null;

        if (_unread)
            button.AddStyleClass(StyleClass.Negative);
        else
            button.RemoveStyleClass(StyleClass.Negative);
    }
}
