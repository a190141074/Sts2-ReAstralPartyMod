using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Online;

public sealed partial class RefreshableTokenRelicSelectionScreen : Control, IOverlayScreen, IScreenContext
{
    private const float OptionWidth = 252f;
    private const float OptionHeight = 396f;
    private const float IconBaseSize = 156f;
    private const float IconSize = 136f;
    private const string CommonRelicBasePath = "res://ReAstralPartyMod/images/ui/relic_base_blue.png";
    private const string UncommonRelicBasePath = "res://ReAstralPartyMod/images/ui/relic_base_purple.png";
    private const string RareRelicBasePath = "res://ReAstralPartyMod/images/ui/relic_base_gold.png";
    private const string AncientTokenBasePath = "res://ReAstralPartyMod/images/ui/relic_real_colorful.png";
    private const string OptionBackgroundPath = "res://ReAstralPartyMod/images/ui/relic_background.png";

    private readonly TaskCompletionSource<RefreshableTokenRelicSelectionResult> _completionSource =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource
        _overlayClosedSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly RunState _runState;
    private readonly Player _owner;
    private readonly Func<IReadOnlyList<RelicModel>, int, IReadOnlySet<ModelId>, IReadOnlyList<RelicModel>> _rerollFunc;
    private readonly List<int> _rerollHistory = [];
    private readonly Dictionary<int, Button> _holdersByIndex = [];
    private readonly Dictionary<int, TextureRect> _relicTexturesByIndex = [];
    private readonly HashSet<ModelId> _seenOptionIds = [];
    private IReadOnlyList<RelicModel> _options;
    private readonly int _startingRerolls;
    private readonly string _subtitlePrefix;
    private readonly string _probabilityText;
    private readonly string _bottomPrompt;
    private readonly bool _showRerollControls;
    private readonly bool _adaptiveDirectLayout;
    private float _optionScale;
    private int _remainingRerolls;

    private VBoxContainer _rootContainer = null!;
    private HBoxContainer _selectionRow = null!;
    private GridContainer _holderContainer = null!;
    private Label _titleLabel = null!;
    private Label _infoLabel = null!;
    private Label _probabilityLabel = null!;
    private Label _bottomPromptLabel = null!;
    private Button _rerollButton = null!;
    private bool _closed;
    private bool _choiceLocked;
    private bool _holdersBuilt;
    private bool _adaptiveLayoutLogged;
    private Viewport? _subscribedViewport;
    private Action? _viewportSizeChangedHandler;

    public NetScreenType ScreenType => NetScreenType.None;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _holdersByIndex.Count > 0 ? _holdersByIndex[0] : _rerollButton;

    private RefreshableTokenRelicSelectionScreen(
        Player owner,
        IReadOnlyList<RelicModel> options,
        int rerollCount,
        string title,
        string subtitlePrefix,
        string probabilityText,
        Func<IReadOnlyList<RelicModel>, int, IReadOnlySet<ModelId>, IReadOnlyList<RelicModel>> rerollFunc,
        bool showRerollControls,
        string bottomPrompt,
        float optionScale,
        bool adaptiveDirectLayout)
    {
        _owner = owner;
        _runState = (RunState)owner.RunState;
        _options = options;
        _startingRerolls = Math.Max(0, rerollCount);
        _remainingRerolls = _startingRerolls;
        _subtitlePrefix = subtitlePrefix;
        _probabilityText = probabilityText;
        _rerollFunc = rerollFunc;
        _showRerollControls = showRerollControls;
        _bottomPrompt = bottomPrompt;
        _adaptiveDirectLayout = adaptiveDirectLayout;
        _optionScale = adaptiveDirectLayout ? 1f : optionScale;

        Name = nameof(RefreshableTokenRelicSelectionScreen);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;

        BuildUi(title);
        UpdateSubtitle();
    }

    public static RefreshableTokenRelicSelectionScreen Create(
        Player owner,
        IReadOnlyList<RelicModel> options,
        int rerollCount,
        string title,
        string subtitlePrefix,
        string probabilityText,
        Func<IReadOnlyList<RelicModel>, int, IReadOnlySet<ModelId>, IReadOnlyList<RelicModel>> rerollFunc)
    {
        return new RefreshableTokenRelicSelectionScreen(owner, options, rerollCount, title, subtitlePrefix,
            probabilityText, rerollFunc, true, title, 1f, false);
    }

    public static RefreshableTokenRelicSelectionScreen CreateDirect(
        Player owner,
        IReadOnlyList<RelicModel> options,
        string title,
        string prompt,
        bool adaptiveLayout = false)
    {
        return new RefreshableTokenRelicSelectionScreen(
            owner,
            options,
            0,
            title,
            string.Empty,
            string.Empty,
            static (currentOptions, _, _) => currentOptions,
            false,
            prompt,
            adaptiveLayout ? 1f : 1.5f,
            adaptiveLayout);
    }

    public Task<RefreshableTokenRelicSelectionResult> WaitForResult()
    {
        return _completionSource.Task;
    }

    public Task WaitUntilClosedAsync()
    {
        return _overlayClosedSource.Task;
    }

    public void Close()
    {
        if (_closed)
            return;

        _closed = true;
        NOverlayStack.Instance?.Remove(this);
    }

    public void AfterOverlayOpened()
    {
        Visible = true;
        if (_adaptiveDirectLayout)
        {
            UpdateAdaptiveLayout();
            SubscribeToViewportResize();
        }

        BuildRelicHoldersIfNeeded();
    }

    public void AfterOverlayClosed()
    {
        UnsubscribeFromViewportResize();
        EnsureCompletedOnForcedClose();
        _closed = true;
        _overlayClosedSource.TrySetResult();
        QueueFree();
    }

    public void AfterOverlayShown()
    {
        Visible = true;
    }

    public void AfterOverlayHidden()
    {
        Visible = false;
    }

    private void BuildUi(string title)
    {
        var backstop = new ColorRect
        {
            Color = new Color(0.03f, 0.03f, 0.05f, 0.62f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        backstop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backstop);

        _titleLabel = new Label
        {
            Name = "Title",
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
            ThemeTypeVariation = "HeaderLarge",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _titleLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        _titleLabel.OffsetTop = 18f;
        _titleLabel.OffsetLeft = -420f;
        _titleLabel.OffsetRight = 420f;
        _titleLabel.OffsetBottom = 84f;
        AddChild(_titleLabel);

        _infoLabel = new Label
        {
            Name = "Info",
            Text = $"{_subtitlePrefix}{_remainingRerolls}",
            HorizontalAlignment = HorizontalAlignment.Right,
            ThemeTypeVariation = "HeaderSmall",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _infoLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _infoLabel.OffsetTop = 28f;
        _infoLabel.OffsetLeft = -540f;
        _infoLabel.OffsetRight = -40f;
        _infoLabel.Visible = _showRerollControls;
        AddChild(_infoLabel);

        _probabilityLabel = new Label
        {
            Name = "Probability",
            Text = _probabilityText,
            HorizontalAlignment = HorizontalAlignment.Right,
            ThemeTypeVariation = "HeaderSmall",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _probabilityLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _probabilityLabel.OffsetTop = 56f;
        _probabilityLabel.OffsetLeft = -540f;
        _probabilityLabel.OffsetRight = -40f;
        _probabilityLabel.Visible = _showRerollControls;
        AddChild(_probabilityLabel);

        _rootContainer = new VBoxContainer
        {
            Name = "RootContainer",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _rootContainer.AddThemeConstantOverride("separation", 10);
        _rootContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _rootContainer.OffsetTop = 76f;
        _rootContainer.OffsetBottom = -104f;
        AddChild(_rootContainer);

        _selectionRow = new HBoxContainer
        {
            Name = "SelectionRow",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _selectionRow.AddThemeConstantOverride("separation", (int)(16f * _optionScale));

        _holderContainer = new GridContainer
        {
            Name = "HolderContainer",
            MouseFilter = MouseFilterEnum.Pass,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        _holderContainer.AddThemeConstantOverride("h_separation", (int)(20f * _optionScale));
        _holderContainer.AddThemeConstantOverride("v_separation", (int)(18f * _optionScale));
        _rootContainer.AddChild(new Control
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0f, 10f)
        });
        _rootContainer.AddChild(_selectionRow);
        _rootContainer.AddChild(new Control
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0f, 8f)
        });

        if (_showRerollControls)
            _selectionRow.AddChild(new Control
            {
                Name = "LeftBalanceSpacer",
                CustomMinimumSize = new Vector2(40f, 0f),
                MouseFilter = MouseFilterEnum.Ignore
            });
        _selectionRow.AddChild(_holderContainer);

        _rerollButton = new Button
        {
            Text = "刷新",
            CustomMinimumSize = new Vector2(112f, 96f)
        };
        _rerollButton.Pressed += OnRerollPressed;
        _rerollButton.AddThemeStyleboxOverride("normal",
            CreateRerollButtonStyle(new Color(0.98f, 0.82f, 0.16f), new Color(1f, 0.9f, 0.4f)));
        _rerollButton.AddThemeStyleboxOverride("hover",
            CreateRerollButtonStyle(new Color(1f, 0.86f, 0.22f), new Color(1f, 0.94f, 0.5f)));
        _rerollButton.AddThemeStyleboxOverride("pressed",
            CreateRerollButtonStyle(new Color(0.92f, 0.76f, 0.1f), new Color(1f, 0.88f, 0.36f)));
        _rerollButton.AddThemeStyleboxOverride("focus",
            CreateRerollButtonStyle(new Color(1f, 0.86f, 0.22f), new Color(1f, 0.94f, 0.5f)));
        _rerollButton.AddThemeStyleboxOverride("disabled",
            CreateRerollButtonStyle(new Color(0.56f, 0.5f, 0.34f, 0.86f), new Color(0.72f, 0.66f, 0.48f, 0.92f)));
        ApplySelectionFontTheme(_rerollButton);
        _rerollButton.AddThemeFontSizeOverride("font_size", 28);
        _rerollButton.AddThemeColorOverride("font_color", new Color(0.08f, 0.08f, 0.08f));
        _rerollButton.AddThemeColorOverride("font_hover_color", new Color(0.08f, 0.08f, 0.08f));
        _rerollButton.AddThemeColorOverride("font_pressed_color", new Color(0.08f, 0.08f, 0.08f));
        _rerollButton.AddThemeColorOverride("font_focus_color", new Color(0.08f, 0.08f, 0.08f));
        _rerollButton.AddThemeColorOverride("font_disabled_color", new Color(0.16f, 0.16f, 0.16f, 0.72f));
        var rerollColumn = new VBoxContainer
        {
            Name = "RerollColumn",
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(132f, 0f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        rerollColumn.AddThemeConstantOverride("separation", 0);
        var rerollCenter = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        rerollCenter.AddChild(_rerollButton);
        rerollColumn.AddChild(new Control
            { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        rerollColumn.AddChild(rerollCenter);
        rerollColumn.AddChild(new Control
            { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        if (_showRerollControls)
            _selectionRow.AddChild(rerollColumn);

        var bottomPromptPanel = new PanelContainer
        {
            Name = "BottomPrompt",
            MouseFilter = MouseFilterEnum.Ignore
        };
        bottomPromptPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        bottomPromptPanel.OffsetLeft = -160f;
        bottomPromptPanel.OffsetRight = 160f;
        bottomPromptPanel.OffsetTop = -92f;
        bottomPromptPanel.OffsetBottom = -24f;
        AddChild(bottomPromptPanel);

        _bottomPromptLabel = new Label
        {
            Text = _bottomPrompt,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = "HeaderMedium",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _bottomPromptLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bottomPromptPanel.AddChild(_bottomPromptLabel);
    }

    private void BuildRelicHoldersIfNeeded()
    {
        if (_holdersBuilt)
            return;

        _holdersBuilt = true;
        BuildRelicHolders();
    }

    private void BuildRelicHolders()
    {
        ClearRelicHolders();
        for (var index = 0; index < _options.Count; index++)
        {
            var relic = _options[index];
            var capturedIndex = index;

            var optionPanel = new PanelContainer
            {
                Name = $"RefreshableTokenOptionPanel_{index}",
                CustomMinimumSize = new Vector2(OptionWidth * _optionScale, OptionHeight * _optionScale),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore
            };
            ApplyOptionPanelTheme(optionPanel);
            _holderContainer.AddChild(optionPanel);

            var cardRoot = new Control
            {
                Name = $"RefreshableTokenOption_{index}",
                CustomMinimumSize = new Vector2(OptionWidth * _optionScale, OptionHeight * _optionScale),
                MouseFilter = MouseFilterEnum.Pass
            };
            optionPanel.AddChild(cardRoot);

            var holderButton = new Button
            {
                Name = $"RefreshableTokenRelicHolder_{index}",
                CustomMinimumSize = new Vector2(OptionWidth * _optionScale, OptionHeight * _optionScale),
                Flat = true,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.All
            };
            var empty = new StyleBoxEmpty();
            holderButton.AddThemeStyleboxOverride("normal", empty);
            holderButton.AddThemeStyleboxOverride("hover", empty);
            holderButton.AddThemeStyleboxOverride("pressed", empty);
            holderButton.AddThemeStyleboxOverride("focus", empty);
            holderButton.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            cardRoot.AddChild(holderButton);

            var titleBar = new PanelContainer
            {
                Name = $"RefreshableTokenTitleBar_{index}",
                MouseFilter = MouseFilterEnum.Ignore
            };
            ApplyOptionTitleBarTheme(titleBar);
            titleBar.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
            titleBar.OffsetLeft = 0f;
            titleBar.OffsetTop = 0f;
            titleBar.OffsetRight = 0f;
            titleBar.OffsetBottom = 48f * _optionScale;
            cardRoot.AddChild(titleBar);

            var title = new Label
            {
                Text = relic.Title.GetFormattedText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            title.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            ApplyUniformTitleTheme(title, _optionScale);
            titleBar.AddChild(title);

            var iconCenter = new CenterContainer
            {
                MouseFilter = MouseFilterEnum.Ignore
            };
            iconCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
            iconCenter.OffsetLeft = 0f;
            var iconVerticalOffset = _showRerollControls ? 0f : IconSize * _optionScale * 0.3f;
            iconCenter.OffsetTop = 56f * _optionScale + iconVerticalOffset;
            iconCenter.OffsetRight = 0f;
            iconCenter.OffsetBottom = 218f * _optionScale + iconVerticalOffset;
            holderButton.AddChild(iconCenter);

            var relicBaseTexture = CreateRelicBaseTexture(relic, IconBaseSize * _optionScale);
            if (relicBaseTexture != null)
                iconCenter.AddChild(relicBaseTexture);

            var relicTexture = CreateRelicTexture(relic, IconSize * _optionScale);
            iconCenter.AddChild(relicTexture);

            var descriptionPanel = new PanelContainer
            {
                Name = $"RefreshableTokenDescriptionPanel_{index}",
                MouseFilter = MouseFilterEnum.Ignore
            };
            descriptionPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
            descriptionPanel.OffsetLeft = 12f * _optionScale;
            descriptionPanel.OffsetTop = (_showRerollControls ? -154f : -132f) * _optionScale;
            descriptionPanel.OffsetRight = -12f * _optionScale;
            descriptionPanel.OffsetBottom = -8f * _optionScale;
            descriptionPanel.AddThemeStyleboxOverride("panel", CreateDescriptionPanelStyle());
            cardRoot.AddChild(descriptionPanel);

            var description = new MegaRichTextLabel
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MaxFontSize = (int)(18f * _optionScale),
                MinFontSize = (int)(14f * _optionScale),
                MouseFilter = MouseFilterEnum.Ignore,
                BbcodeEnabled = true
            };
            description.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            ApplyDefaultMegaRichTextTheme(description);
            description.AddThemeColorOverride("default_color", new Color(0.98f, 0.98f, 0.98f, 0.96f));
            description.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0f));
            description.AddThemeConstantOverride("shadow_offset_x", 0);
            description.AddThemeConstantOverride("shadow_offset_y", 0);
            description.SetTextAutoSize(relic.DynamicDescription.GetFormattedText());
            descriptionPanel.AddChild(description);

            holderButton.Pressed += () => OnRelicSelected(capturedIndex);
            holderButton.MouseEntered += () => ShowHoverTip(holderButton, relicTexture, relic);
            holderButton.MouseExited += () => HideHoverTip(holderButton, relicTexture);

            _holdersByIndex[index] = holderButton;
            _relicTexturesByIndex[index] = relicTexture;
            _seenOptionIds.Add(relic.CanonicalInstance?.Id ?? relic.Id);
        }

        _holderContainer.Columns = _showRerollControls
            ? ResolveOptionColumns(_options.Count)
            : ResolveDirectOptionColumns(_options.Count);
        ConfigureHolderFocusNeighbors();
    }

    private void SubscribeToViewportResize()
    {
        var viewport = GetViewport();
        if (viewport == null)
            return;

        _subscribedViewport = viewport;
        _viewportSizeChangedHandler = UpdateAdaptiveLayout;
        viewport.SizeChanged += _viewportSizeChangedHandler;
    }

    private void UnsubscribeFromViewportResize()
    {
        if (_subscribedViewport != null &&
            IsInstanceValid(_subscribedViewport) &&
            _viewportSizeChangedHandler != null)
            _subscribedViewport.SizeChanged -= _viewportSizeChangedHandler;

        _subscribedViewport = null;
        _viewportSizeChangedHandler = null;
    }

    private void UpdateAdaptiveLayout()
    {
        if (!_adaptiveDirectLayout || _holderContainer == null)
            return;

        var viewportSize = GetViewport()?.GetVisibleRect().Size ?? Size;
        var columns = ResolveDirectOptionColumns(_options.Count);
        var rows = Math.Max(1, (int)Math.Ceiling(_options.Count / (double)columns));
        const float horizontalMargin = 48f;
        const float verticalMargin = 180f;
        var baseWidth = columns * OptionWidth + Math.Max(0, columns - 1) * 20f;
        var baseHeight = rows * OptionHeight + Math.Max(0, rows - 1) * 18f;
        var availableWidth = Math.Max(1f, viewportSize.X - horizontalMargin * 2f);
        var availableHeight = Math.Max(1f, viewportSize.Y - verticalMargin);
        var resolvedScale = Math.Clamp(
            Math.Min(1.5f, Math.Min(availableWidth / baseWidth, availableHeight / baseHeight)),
            0.55f,
            1.5f);

        var scaleChanged = Math.Abs(resolvedScale - _optionScale) >= 0.01f;
        if (!scaleChanged && _adaptiveLayoutLogged)
            return;

        if (scaleChanged)
        {
            _optionScale = resolvedScale;
            _selectionRow.AddThemeConstantOverride("separation", (int)(16f * _optionScale));
            _holderContainer.AddThemeConstantOverride("h_separation", (int)(20f * _optionScale));
            _holderContainer.AddThemeConstantOverride("v_separation", (int)(18f * _optionScale));
        }

        MainFile.Logger.Info(
            $"[HkFallIncident] adaptive relic layout | options={_options.Count} viewport={viewportSize} columns={columns} rows={rows} scale={_optionScale:0.###}");
        _adaptiveLayoutLogged = true;

        if (scaleChanged && _holdersBuilt)
            BuildRelicHolders();
    }

    private void ClearRelicHolders()
    {
        foreach (var child in _holderContainer.GetChildren())
            child.QueueFree();

        _holdersByIndex.Clear();
        _relicTexturesByIndex.Clear();
    }

    private void OnRerollPressed()
    {
        if (!_showRerollControls || _choiceLocked || _remainingRerolls <= 0)
            return;

        var rerollOrdinal = _rerollHistory.Count;
        var rerolled = _rerollFunc(_options, rerollOrdinal, _seenOptionIds);
        if (rerolled.Count == 0)
            return;

        _options = rerolled;
        _rerollHistory.Add(rerollOrdinal);
        _remainingRerolls = Math.Max(0, _remainingRerolls - 1);
        foreach (var relic in _options)
            _seenOptionIds.Add(relic.CanonicalInstance?.Id ?? relic.Id);
        BuildRelicHolders();
        UpdateSubtitle();
    }

    private void OnRelicSelected(int index)
    {
        if (_choiceLocked || index < 0 || index >= _options.Count)
            return;

        _choiceLocked = true;
        Complete(_options[index]);
    }

    private void Complete(RelicModel? selectedRelic)
    {
        var selectedIndex = selectedRelic == null ? -1 : IndexOfRelic(_options, selectedRelic);
        _completionSource.TrySetResult(new RefreshableTokenRelicSelectionResult
        {
            SelectedRelic = selectedRelic,
            SelectedIndex = selectedIndex,
            StartingRerolls = _startingRerolls,
            RemainingRerolls = _remainingRerolls,
            RerollHistory = _rerollHistory.ToList(),
            FinalOptions = _options.ToList()
        });
        Close();
    }

    private void EnsureCompletedOnForcedClose()
    {
        if (_completionSource.Task.IsCompleted)
            return;

        var fallbackRelic = _options.FirstOrDefault();
        _completionSource.TrySetResult(new RefreshableTokenRelicSelectionResult
        {
            SelectedRelic = fallbackRelic,
            SelectedIndex = fallbackRelic == null ? -1 : 0,
            StartingRerolls = _startingRerolls,
            RemainingRerolls = _remainingRerolls,
            RerollHistory = _rerollHistory.ToList(),
            FinalOptions = _options.ToList()
        });
    }

    private void UpdateSubtitle()
    {
        if (!_showRerollControls)
            return;

        _rerollButton.Text = $"刷新\nx{_remainingRerolls}";
        _infoLabel.Text = $"{_subtitlePrefix}{_remainingRerolls}";
        _rerollButton.Disabled = _choiceLocked || _remainingRerolls <= 0;
    }

    private void ConfigureHolderFocusNeighbors()
    {
        var holders = _holdersByIndex.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToList();
        if (holders.Count == 0)
            return;

        var columns = Math.Max(1, _holderContainer.Columns);
        for (var i = 0; i < holders.Count; i++)
        {
            var leftIndex = i > 0 ? i - 1 : holders.Count - 1;
            var rightIndex = i < holders.Count - 1 ? i + 1 : 0;
            var upIndex = i - columns >= 0 ? i - columns : i;
            var downIndex = i + columns < holders.Count ? i + columns : -1;

            holders[i].FocusNeighborTop = holders[upIndex].GetPath();
            holders[i].FocusNeighborBottom = downIndex >= 0
                ? holders[downIndex].GetPath()
                : _showRerollControls
                    ? _rerollButton.GetPath()
                    : holders[i].GetPath();
            holders[i].FocusNeighborLeft = holders[leftIndex].GetPath();
            holders[i].FocusNeighborRight = holders[rightIndex].GetPath();
        }

        if (_showRerollControls)
        {
            _rerollButton.FocusNeighborTop = holders[0].GetPath();
            _rerollButton.FocusNeighborLeft = holders[^1].GetPath();
            _rerollButton.FocusNeighborRight = holders[0].GetPath();
        }
    }

    private static int IndexOfRelic(IReadOnlyList<RelicModel> relics, RelicModel relic)
    {
        for (var i = 0; i < relics.Count; i++)
        {
            var left = relics[i].CanonicalInstance?.Id ?? relics[i].Id;
            var right = relic.CanonicalInstance?.Id ?? relic.Id;
            if (left == right)
                return i;
        }

        return -1;
    }

    private static void ShowHoverTip(Control owner, TextureRect relicTexture, RelicModel relic)
    {
        relicTexture.Scale = Vector2.One * 1.06f;
        var tipSet = NHoverTipSet.CreateAndShow(owner, relic.HoverTips, HoverTip.GetHoverTipAlignment(owner));
        tipSet?.SetAlignment(relicTexture, HoverTip.GetHoverTipAlignment(owner));
    }

    private static void HideHoverTip(Control owner, TextureRect relicTexture)
    {
        relicTexture.Scale = Vector2.One;
        NHoverTipSet.Remove(owner);
    }

    private static void ApplyDefaultMegaLabelTheme(MegaLabel label)
    {
        var font = label.GetThemeDefaultFont();
        if (font != null)
            label.AddThemeFontOverride("font", font);

        var fontSize = label.GetThemeDefaultFontSize();
        if (fontSize > 0)
            label.AddThemeFontSizeOverride("font_size", fontSize);
    }

    private static void ApplyDefaultMegaRichTextTheme(MegaRichTextLabel label)
    {
        var font = label.GetThemeDefaultFont();
        if (font != null)
        {
            label.AddThemeFontOverride("normal_font", font);
            label.AddThemeFontOverride("bold_font", font);
            label.AddThemeFontOverride("italics_font", font);
            label.AddThemeFontOverride("bold_italics_font", font);
            label.AddThemeFontOverride("mono_font", font);
        }

        var fontSize = label.GetThemeDefaultFontSize();
        if (fontSize > 0)
        {
            label.AddThemeFontSizeOverride("normal_font_size", fontSize);
            label.AddThemeFontSizeOverride("bold_font_size", fontSize);
            label.AddThemeFontSizeOverride("italics_font_size", fontSize);
            label.AddThemeFontSizeOverride("bold_italics_font_size", fontSize);
            label.AddThemeFontSizeOverride("mono_font_size", fontSize);
        }
    }

    private static void ApplyUniformTitleTheme(Label label, float scale)
    {
        label.AddThemeFontSizeOverride("font_size", (int)(22f * scale));
        label.AddThemeColorOverride("font_color", new Color(1f, 0.86f, 0.2f));
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
    }

    private static void ApplySelectionFontTheme(Control control)
    {
        var font = control.GetThemeDefaultFont();
        if (font != null)
            control.AddThemeFontOverride("font", font);
    }

    private static Texture2D? GetDisplayTexture(RelicModel relic)
    {
        return relic.BigIcon ?? relic.Icon;
    }

    private static Texture2D? GetRelicBaseTexture(RelicModel relic)
    {
        if (TokenRelicRegistry.IsAncientTokenRelic(relic))
            return GD.Load<Texture2D>(AncientTokenBasePath);

        return relic.Rarity switch
        {
            RelicRarity.Common => GD.Load<Texture2D>(CommonRelicBasePath),
            RelicRarity.Uncommon => GD.Load<Texture2D>(UncommonRelicBasePath),
            RelicRarity.Rare => GD.Load<Texture2D>(RareRelicBasePath),
            _ => null
        };
    }

    private static void ApplyOptionPanelTheme(PanelContainer panel)
    {
        var background = GD.Load<Texture2D>(OptionBackgroundPath);
        if (background == null)
            return;

        var style = new StyleBoxTexture
        {
            Texture = background,
            TextureMarginLeft = 24f,
            TextureMarginTop = 24f,
            TextureMarginRight = 24f,
            TextureMarginBottom = 24f,
            ModulateColor = Colors.White,
            ContentMarginLeft = 0f,
            ContentMarginRight = 0f,
            ContentMarginTop = 0f,
            ContentMarginBottom = 0f
        };
        panel.AddThemeStyleboxOverride("panel", style);
    }

    private static void ApplyOptionTitleBarTheme(PanelContainer panel)
    {
        var style = new StyleBoxFlat
        {
            BgColor = Colors.Black
        };
        style.SetCornerRadiusAll(0);
        style.ContentMarginLeft = 12f;
        style.ContentMarginRight = 12f;
        style.ContentMarginTop = 6f;
        style.ContentMarginBottom = 6f;
        panel.AddThemeStyleboxOverride("panel", style);
    }

    private static StyleBoxFlat CreateDescriptionPanelStyle()
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0f)
        };
        style.SetCornerRadiusAll(20);
        style.ContentMarginLeft = 14f;
        style.ContentMarginRight = 14f;
        style.ContentMarginTop = 10f;
        style.ContentMarginBottom = 10f;
        return style;
    }

    private static TextureRect? CreateRelicBaseTexture(RelicModel relic, float sideLength)
    {
        var texture = GetRelicBaseTexture(relic);
        if (texture == null)
            return null;

        return new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Texture = texture,
            CustomMinimumSize = new Vector2(sideLength, sideLength),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize
        };
    }

    private static TextureRect CreateRelicTexture(RelicModel relic, float sideLength)
    {
        return new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Texture = GetDisplayTexture(relic),
            CustomMinimumSize = new Vector2(sideLength, sideLength),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize
        };
    }

    private static StyleBoxFlat CreateRerollButtonStyle(Color background, Color border)
    {
        var style = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            ShadowColor = new Color(0f, 0f, 0f, 0.16f),
            ShadowSize = 8,
            ShadowOffset = new Vector2(0f, 4f)
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(18);
        style.ContentMarginLeft = 6;
        style.ContentMarginRight = 6;
        style.ContentMarginTop = 4;
        style.ContentMarginBottom = 4;
        return style;
    }

    private static int ResolveOptionColumns(int optionCount)
    {
        if (optionCount <= 3)
            return optionCount;
        if (optionCount <= 6)
            return 3;
        return 4;
    }

    private static int ResolveDirectOptionColumns(int optionCount)
    {
        return Math.Min(4, Math.Max(1, optionCount));
    }
}

public sealed class RefreshableTokenRelicSelectionResult
{
    public required RelicModel? SelectedRelic { get; init; }
    public required int SelectedIndex { get; init; }
    public required int StartingRerolls { get; init; }
    public required int RemainingRerolls { get; init; }
    public required IReadOnlyList<int> RerollHistory { get; init; }
    public required IReadOnlyList<RelicModel> FinalOptions { get; init; }
}
