using Content.Goobstation.Shared.MassMedia;
using Content.Server.Station.Systems;
using Content.Shared.CartridgeLoader.Cartridges;
using Content.Shared.MassMedia.Components;
using Content.Shared.MassMedia.Systems;
using Robust.Server.GameObjects;

namespace Content.Goobstation.Server.MassMedia;

public sealed partial class NewsReaderSystem : EntitySystem
{
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnUiOpened(Entity<NewsReaderComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (NewsReaderUiKey.Key.Equals(args.UiKey))
            UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnAction(Entity<NewsReaderComponent> ent, ref NewsReaderActionMessage args)
    {
        switch (args.Action)
        {
            case NewsReaderUiAction.Next:
                ent.Comp.ArticleNumber++;
                break;
            case NewsReaderUiAction.Prev:
                ent.Comp.ArticleNumber--;
                break;
            case NewsReaderUiAction.NotificationSwitch:
                ent.Comp.NotificationOn = !ent.Comp.NotificationOn;
                break;
        }

        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnArticlePublished(ref NewsArticlePublishedEvent args)
    {
        var ev = new NewsReaderNotificationEvent(args.Article.Title);
        var query = EntityQueryEnumerator<NewsReaderComponent>();
        while (query.MoveNext(out var uid, out var reader))
        {
            UpdateUi((uid, reader));

            if (reader.NotificationOn)
                RaiseLocalEvent(uid, ref ev);
        }
    }

    [SubscribeLocalEvent]
    private void OnArticleDeleted(ref NewsArticleDeletedEvent args)
    {
        var query = EntityQueryEnumerator<NewsReaderComponent>();
        while (query.MoveNext(out var uid, out var reader))
        {
            UpdateUi((uid, reader));
        }
    }

    private void UpdateUi(Entity<NewsReaderComponent> ent)
    {
        var articles = CompOrNull<StationNewsComponent>(_station.GetOwningStation(ent.Owner))?.Articles;
        if (articles == null || articles.Count == 0)
        {
            ent.Comp.ArticleNumber = 0;
            _ui.SetUiState(ent.Owner,
                NewsReaderUiKey.Key,
                new NewsReaderEmptyBoundUserInterfaceState(ent.Comp.NotificationOn));
            return;
        }

        ent.Comp.ArticleNumber = Math.Clamp(ent.Comp.ArticleNumber, 0, articles.Count - 1);
        _ui.SetUiState(ent.Owner,
            NewsReaderUiKey.Key,
            new NewsReaderBoundUserInterfaceState(
                articles[ent.Comp.ArticleNumber],
                ent.Comp.ArticleNumber + 1,
                articles.Count,
                ent.Comp.NotificationOn));
    }
}
