using System.Linq;
using Content.Shared.Database;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Administration.UI.BanPanel;

public sealed partial class BanPanel
{
    private readonly Dictionary<BanScopeDef, CheckBox> _scopeCheckboxes = new();

    private enum ScopeModes
    {
        All,
        Selected,
    }

    private void InitializeScopes()
    {
        ScopeOption.AddItem(Loc.GetString("ban-scope-panel-all"), (int) ScopeModes.All);
        ScopeOption.AddItem(Loc.GetString("ban-scope-panel-selected"), (int) ScopeModes.Selected);
        ScopeOption.OnItemSelected += args =>
        {
            ScopeOption.SelectId(args.Id);
            ScopeOption.ModulateSelfOverride = null;
            ScopeContainer.Visible = args.Id == (int) ScopeModes.Selected;
        };
    }

    public void UpdateScopeOptions(string[] tags, string[] servers)
    {
        var pressed = _scopeCheckboxes.Where(p => p.Value.Pressed).Select(p => p.Key).ToHashSet();

        _scopeCheckboxes.Clear();
        PopulateScopes(ScopeTags, BanScopeType.Tag, tags, pressed);
        PopulateScopes(ScopeServers, BanScopeType.Server, servers, pressed);
        ScopeTagsRow.Visible = tags.Length > 0;
        ScopeServersRow.Visible = servers.Length > 0;
    }

    private void PopulateScopes(Control container, BanScopeType type, string[] values, HashSet<BanScopeDef> pressed)
    {
        container.RemoveAllChildren();
        foreach (var value in values)
        {
            var scope = new BanScopeDef(type, value);
            var checkbox = new CheckBox
            {
                Text = value,
                Pressed = pressed.Contains(scope),
                Margin = new Thickness(0, 0, 8, 0),
            };
            checkbox.OnPressed += _ => ScopeOption.ModulateSelfOverride = null;

            _scopeCheckboxes[scope] = checkbox;
            container.AddChild(checkbox);
        }
    }

    private bool TryGetScopes(out BanScopeDef[]? scopes)
    {
        scopes = null;
        if (ScopeOption.SelectedId == (int) ScopeModes.All)
            return true;

        scopes = _scopeCheckboxes.Where(p => p.Value.Pressed).Select(p => p.Key).ToArray();
        if (scopes.Length > 0)
            return true;

        ScopeOption.ModulateSelfOverride = Color.Red;
        Tabs.CurrentTab = (int) TabNumbers.BasicInfo;
        return false;
    }
}
