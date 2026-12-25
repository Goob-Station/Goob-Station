using System.Numerics;
using Content.Client.CartridgeLoader.Cartridges;
using Content.Client.UserInterface.Controls;
using Content.Goobstation.Shared.MassMedia;
using Content.Shared.CartridgeLoader.Cartridges;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Goobstation.Client.MassMedia;

[UsedImplicitly]
public sealed class NewsReaderBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private NewsReaderUiFragment? _fragment;

    protected override void Open()
    {
        base.Open();

        _fragment = new NewsReaderUiFragment();
        _fragment.OnNextButtonPressed += () => SendMessage(new NewsReaderActionMessage(NewsReaderUiAction.Next));
        _fragment.OnPrevButtonPressed += () => SendMessage(new NewsReaderActionMessage(NewsReaderUiAction.Prev));
        _fragment.OnNotificationSwithPressed +=
            () => SendMessage(new NewsReaderActionMessage(NewsReaderUiAction.NotificationSwitch));

        var window = this.CreateWindow<FancyWindow>();
        window.Title = Loc.GetString("news-read-ui-default-title");
        window.SetSize = new Vector2(480, 440);
        window.MinSize = new Vector2(360, 300);
        window.ContentsContainer.AddChild(_fragment);

        if (State != null)
            UpdateState(State);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        switch (state)
        {
            case NewsReaderBoundUserInterfaceState article:
                _fragment?.UpdateState(article.Article, article.TargetNum, article.TotalNum, article.NotificationOn);
                break;
            case NewsReaderEmptyBoundUserInterfaceState empty:
                _fragment?.UpdateEmptyState(empty.NotificationOn);
                break;
        }
    }
}
