// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Globalization;
using System.Linq;
using Content.Client.Stylesheets;
using Content.Shared.Light;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.Administration.UI;

internal sealed class StationSunlightWindow : DefaultWindow
{
    // Coalesce slider edits so dragging does not flood the server or overwrite an in-progress preview.
    private const float SendInterval = 0.12f;

    private readonly Action<StationSunlightSettingsChange> _send;
    private readonly Dictionary<SunlightSetting, Action<float>> _controls = new();
    private readonly Dictionary<SunlightSetting, float> _changes = new();
    private readonly ColorSelectorSliders _color = new() { SelectorType = ColorSelectorSliders.ColorSelectorType.Hsv };
    private readonly ColorSelectorSliders _skyColor = new() { SelectorType = ColorSelectorSliders.ColorSelectorType.Hsv };
    private Color? _pendingColor;
    private Color? _pendingSkyColor;
    private bool _applying;
    private bool _ready;
    private float _sendCooldown;
    private float _colorCooldown;

    public StationSunlightWindow(Action<StationSunlightSettingsChange> send)
    {
        _send = send;
        Title = Loc.GetString("station-sunlight-title");
        MinSize = new(500, 340);
        SetSize = new(620, 640);

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 7,
            HorizontalExpand = true,
            Margin = new Thickness(10, 6),
        };

        foreach (var option in StationSunlightSettings.Options)
        {
            switch (option.Setting)
            {
                case SunlightSetting.Speed:
                    AddHeading(content, "station-sunlight-star-heading");
                    AddOption(content, option);
                    content.AddChild(new Label { Text = Loc.GetString("station-sunlight-color") });
                    content.AddChild(_color);
                    _color.OnColorChanged += color =>
                    {
                        if (_applying || !_ready)
                            return;
                        _pendingColor = color;
                        _colorCooldown = 2f * SendInterval;
                    };
                    break;
                case SunlightSetting.Ambient:
                    AddHeading(content, "station-sunlight-environment-heading");
                    AddOption(content, option);
                    break;
                case SunlightSetting.Atmosphere:
                    AddOption(content, option);
                    content.AddChild(new Label { Text = Loc.GetString("station-sunlight-sky-color") });
                    content.AddChild(_skyColor);
                    _skyColor.OnColorChanged += color =>
                    {
                        if (_applying || !_ready)
                            return;
                        _pendingSkyColor = color;
                        _colorCooldown = 2f * SendInterval;
                    };
                    break;
                case SunlightSetting.Calculate:
                    AddHeading(content, "station-sunlight-render-heading");
                    AddOption(content, option);
                    break;
                case SunlightSetting.Temporal:
                    AddHeading(content, "station-sunlight-filter-heading");
                    AddOption(content, option);
                    break;
                default:
                    AddOption(content, option);
                    break;
            }
        }

        ContentsContainer.AddChild(new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = { content },
        });
    }

    private static void AddHeading(Control container, string label)
    {
        container.AddChild(new Label { Text = Loc.GetString(label), StyleClasses = { StyleClass.LabelHeading } });
    }

    private void AddOption(Control container, SunlightOption option)
    {
        var title = Loc.GetString(option.Label);
        if (option.CVar is CVarDef<bool>)
        {
            var toggle = new CheckBox { Text = title };
            toggle.OnToggled += args => QueueChange(option, args.Pressed ? 1f : 0f);
            _controls.Add(option.Setting, value => toggle.Pressed = value >= 0.5f);
            container.AddChild(toggle);
            return;
        }

        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            HorizontalExpand = true,
            Children = { new Label { Text = title, MinWidth = 220, VerticalAlignment = VAlignment.Center } },
        };
        container.AddChild(row);

        var slider = new Slider
        {
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
            MinWidth = 120,
            MinValue = option.Setting == SunlightSetting.Speed ? -5f : option.Min,
            MaxValue = option.Setting == SunlightSetting.Speed ? 5f : option.Max,
            Rounded = true,
            RoundingDecimals = option.Decimals,
        };
        var entry = new LineEdit { MinWidth = 78, MaxWidth = 78, ToolTip = Loc.GetString("station-sunlight-numeric-tooltip") };
        slider.OnValueChanged += _ =>
        {
            entry.Text = Format(option, slider.Value);
            QueueChange(option, slider.Value);
        };
        slider.OnReleased += _ => FlushChanges();
        entry.OnTextEntered += args =>
        {
            if ((!float.TryParse(args.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
                 && !float.TryParse(args.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                || !float.IsFinite(value))
                return;

            value = MathF.Round(Math.Clamp(value, option.Min, option.Max), option.Decimals);
            entry.Text = Format(option, value);
            slider.SetValueWithoutEvent(value);
            QueueChange(option, value);
            FlushChanges();
        };
        _controls.Add(option.Setting, value =>
        {
            if (slider.Grabbed || entry.HasKeyboardFocus() || !float.IsFinite(value))
                return;
            entry.Text = Format(option, value);
            slider.SetValueWithoutEvent(value);
        });
        row.AddChild(slider);
        row.AddChild(entry);
    }

    private static string Format(SunlightOption option, float value) =>
        value.ToString($"F{option.Decimals}", CultureInfo.CurrentCulture);

    private void QueueChange(SunlightOption option, float value)
    {
        if (_ready && !_applying)
            _changes[option.Setting] = value;
    }

    /// <summary>
    /// Updates the window from server settings while preserving pending local edits.
    /// </summary>
    public void Apply(StationSunlightSettingsState settings)
    {
        _applying = true;
        foreach (var value in settings.Values)
        {
            if (!_changes.ContainsKey(value.Setting) && _controls.TryGetValue(value.Setting, out var apply))
                apply(value.Value);
        }

        if (_colorCooldown <= 0f)
        {
            _color.Color = settings.Color;
            _skyColor.Color = settings.SkyColor;
        }
        _applying = false;
        _ready = true;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _sendCooldown = Math.Max(0f, _sendCooldown - args.DeltaSeconds);
        _colorCooldown = Math.Max(0f, _colorCooldown - args.DeltaSeconds);
        if (_sendCooldown <= 0f)
            FlushChanges();
    }

    /// <summary>
    /// Sends queued values so closing the window preserves the final drag position.
    /// </summary>
    public void FlushChanges()
    {
        if (_changes.Count == 0 && _pendingColor == null && _pendingSkyColor == null)
            return;

        _send(new StationSunlightSettingsChange(_changes.Select(pair => new SunlightSettingValue(pair.Key, pair.Value)).ToArray(),
            _pendingColor, _pendingSkyColor));
        _changes.Clear();
        _pendingColor = null;
        _pendingSkyColor = null;
        _sendCooldown = SendInterval;
    }
}
