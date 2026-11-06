// 用途：挂载指令栏，处理热键和队友头像目标选择。
// 作者：待填写。
// 修改记录：2026-11-06，入口移至能量球旁、移除冗余提示，附魔三选一使用统一局部布局。
// 历史记录：2026-11-06，接入可拖动入口并纠正 PersonMousyLianBeta 类型引用。
// 历史记录：2026-11-06，调整为二选一、原生提示与手牌下层；新增持有者专属战斗交互。
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Debug;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Commands;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Utils;
using STS2RitsuLib;
using STS2RitsuLib.RuntimeInput;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.MousyBeta;

internal sealed partial class MousyBetaUiController : Node
{
    private static bool _registered;
    private static MousyBetaUiController? _instance;
    private MousyBetaFloatingView? _bar;
    private PersonMousyLianBeta? _relic;
    private bool _aidArmed;
    private double _elapsed;
    private NCombatRoom? _failedRoom;
    private string? _failedLanguage;

    /// <summary>注册动作、热键和界面生命周期。无入参、无返回值；注册异常向上传播。</summary>
    public static void Register()
    {
        if (_registered) return;
        MousyBetaUiPreferences.Register();
        MousyBetaCommandAction.Register();
        MousyBetaChoiceScope.Register();
        foreach (var command in Enum.GetValues<MousyBetaCommand>())
            RuntimeHotkeyService.Register(MousyBetaCommandBar.Keys[(int)command],
                () => _instance?.Invoke(command, true), new RuntimeHotkeyOptions
                {
                    Id = $"ReAstralPartyMod.mousy_beta.{command}",
                    DisplayName = $"鼠鼠β：{MousyBetaText.Names[(int)command]}", Category = "鼠鼠β",
                    SuppressWhenTextInputFocused = true, SuppressWhenDevConsoleVisible = true
                });
        RitsuLibFramework.SubscribeLifecycleOnce<MainMenuReadyEvent>(_ => EnsureController());
        RitsuLibFramework.SubscribeLifecycleOnce<GameReadyEvent>(_ => EnsureController());
        RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(_ => EnsureController(), false);
        RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(_ => EnsureController(), false);
        RitsuLibFramework.SubscribeLifecycle<CombatStartingEvent>(_ => EnsureController(), false);
        RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ => _instance?.RemoveBar(), false);
        RitsuLibFramework.SubscribeLifecycle<RunEndedEvent>(_ => _instance?.RemoveBar(), false);
        _registered = true;
    }

    /// <summary>在游戏根节点安装唯一控制器。无入参、无返回值，不主动抛出异常。</summary>
    private static void EnsureController()
    {
        if (GodotObject.IsInstanceValid(_instance) || NGame.Instance == null) return;
        _instance = new MousyBetaUiController { Name = nameof(MousyBetaUiController) };
        NGame.Instance.CallDeferred(Node.MethodName.AddChild, _instance);
    }

    /// <summary>定期刷新本地持有者界面。入参为帧间隔，无返回值，不主动抛出异常。</summary>
    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_elapsed < 0.1) return;
        _elapsed = 0;
        MousyBetaChoiceScope.PollAll();
        var room = NCombatRoom.Instance;
        var localId = RunManager.Instance.NetService?.NetId;
        var relic = RunManager.Instance.DebugOnlyGetState()?.Players.FirstOrDefault(p => p.NetId == localId)
            ?.Relics.OfType<PersonMousyLianBeta>().FirstOrDefault();
        if (relic == null || !CombatManager.Instance.IsInProgress || room?.Ui?.IsNodeReady() != true)
        {
            RemoveBar();
            _failedRoom = null;
            MousyBetaCommandAction.ClearLocalState();
            return;
        }
        var language = MegaCrit.Sts2.Core.Localization.LocManager.Instance.Language;
        if (ReferenceEquals(room, _failedRoom) && language == _failedLanguage) return;
        try
        {
            var energy = EnergyBounds(room.Ui);
            // 能量节点尚无可见尺寸时延后挂载，不能先显示在错误位置。
            if (energy == null) return;
            if (!GodotObject.IsInstanceValid(_bar) || _bar!.GetParent() != room.Ui)
            {
                // 原版选牌会保存并恢复手牌索引，期间插入节点会让恢复位置失效。
                if (room.Ui.Hand.IsInCardSelection) return;
                RemoveBar();
                _bar = new MousyBetaFloatingView(command => Invoke(command, false), MenuAllowed,
                    MousyBetaUiPreferences.Load(), MousyBetaUiPreferences.Save, relic.PackedIconPath, energy.Value);
                AttachBelowHand(room.Ui, room.Ui.Hand, _bar);
            }
            _relic = relic;
            if (relic.Owner.PlayerCombatState?.Phase != PlayerTurnPhase.Play) _aidArmed = false;
            _bar.Refresh(relic, InputAllowed(), _aidArmed, ContextAllowed(), Obstacles(room.Ui), energy.Value);
            _failedRoom = null;
        }
        catch (Exception e)
        {
            RemoveBar();
            _failedRoom = room;
            _failedLanguage = language;
            MainFile.Logger.Error($"[鼠鼠β] 指令栏初始化失败，本场停止重复刷新：{e}");
        }
    }

    /// <summary>把指令栏放在手牌之前。入参为战斗界面、手牌和指令栏，无返回值；节点操作异常向上传播。</summary>
    internal static void AttachBelowHand(Control ui, Control hand, Control bar)
    {
        ui.AddChild(bar);
        ui.MoveChild(bar, hand.GetIndex());
    }

    /// <summary>判断本地界面是否允许指令输入。无入参，返回结果，不主动抛出异常。</summary>
    private bool InputAllowed() => ContextAllowed() && !MousyBetaCommandAction.Pending(_relic!);

    /// <summary>判断战斗界面是否允许鼠鼠交互。无入参，返回结果，不主动抛出异常。</summary>
    private bool ContextAllowed() => _relic != null && _relic.Owner.Creature is { IsDead: false }
        && NOverlayStack.Instance?.Peek() == null
        && !ConsoleVisible()
        && NCombatRoom.Instance?.Ui.Hand.IsInCardSelection != true
        && _bar?.GetViewport().GuiGetFocusOwner() is not LineEdit and not TextEdit
        && !MousyBetaChoiceScope.IsSelecting(_relic);

    /// <summary>判断图标与菜单是否可交互，敌方回合仍可查看。无入参，返回许可，不主动抛出异常。</summary>
    private bool MenuAllowed() => GodotObject.IsInstanceValid(_bar) && _bar!.IsVisibleInTree()
        && !_aidArmed && CombatManager.Instance.IsInProgress && InputAllowed();

    /// <summary>把能量球和结束回合区域转换到战斗界面坐标。入参为界面，返回障碍集合，不主动抛出异常。</summary>
    private static IReadOnlyList<Rect2> Obstacles(MegaCrit.Sts2.Core.Nodes.Combat.NCombatUi ui)
    {
        var controls = ui.EnergyCounterContainer.GetChildren().OfType<Control>()
            .Append(ui.EnergyCounterContainer).Append(ui.EndTurnButton);
        return VisibleBounds(ui, controls);
    }

    /// <summary>测量能量球实际可见区域。入参为战斗界面，返回区域或空值，不主动抛出异常。</summary>
    internal static Rect2? EnergyBounds(MegaCrit.Sts2.Core.Nodes.Combat.NCombatUi ui)
    {
        var bounds = VisibleBounds(ui, ui.EnergyCounterContainer.GetChildren().OfType<Control>()
            .Append(ui.EnergyCounterContainer));
        return bounds.Count == 0 ? null : bounds.Aggregate((left, right) => left.Merge(right));
    }

    /// <summary>将可见控件转换到父界面坐标。入参为界面与控件，返回有效区域集合，不主动抛出异常。</summary>
    private static IReadOnlyList<Rect2> VisibleBounds(Control ui, IEnumerable<Control> controls)
    {
        var inverse = ui.GetGlobalTransformWithCanvas().AffineInverse();
        return controls.Where(control => control.IsVisibleInTree() && control.Size.X > 0 && control.Size.Y > 0)
            .Select(control =>
            {
                var transform = inverse * control.GetGlobalTransformWithCanvas();
                var rect = new Rect2(transform * Vector2.Zero, Vector2.Zero);
                rect = rect.Expand(transform * new Vector2(control.Size.X, 0));
                rect = rect.Expand(transform * new Vector2(0, control.Size.Y));
                return rect.Expand(transform * control.Size);
            }).ToArray();
    }

    /// <summary>安全读取控制台显示状态。无入参，返回是否屏蔽输入；控制台尚未建立时也屏蔽。</summary>
    private static bool ConsoleVisible()
    {
        try { return NDevConsole.Instance.Visible; }
        catch (InvalidOperationException) { return true; }
    }

    /// <summary>由按钮或热键发起同一条请求。入参为指令与是否来自热键，无返回值；请求异常向上传播。</summary>
    private void Invoke(MousyBetaCommand command, bool hotkey)
    {
        if (!InputAllowed() || _relic == null || MousyBetaCommands.UnavailableReason(_relic, command) != "") return;
        _bar?.SuspendTips();
        if (hotkey) _bar!.GetViewport().SetInputAsHandled();
        if (command == MousyBetaCommand.Aid)
        {
            if (!hotkey)
            {
                _aidArmed = !_aidArmed;
                _bar?.Suspend();
                return;
            }
            var target = AvatarAtMouse();
            if (!MousyBetaCommands.CanAid(_relic.Owner, target)) return;
            MousyBetaCommandAction.Request(_relic, command, target!.NetId);
            _aidArmed = false;
            return;
        }
        _aidArmed = false;
        if (command is MousyBetaCommand.Enchant or MousyBetaCommand.Construct) _bar?.Suspend();
        MousyBetaCommandAction.Request(_relic, command);
    }

    /// <summary>处理援助目标点击与取消。入参为输入事件，无返回值，不主动抛出异常。</summary>
    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey key && ShouldToggleMenu(key, MenuAllowed()))
        {
            if (_bar!.ToggleMenu()) GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            if (MousyBetaHandSelection.CancelOwned())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!_aidArmed) return;
            _aidArmed = false;
            GetViewport().SetInputAsHandled();
        }
        if (!_aidArmed) return;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
            && InputAllowed() && _relic != null)
        {
            var target = AvatarAtMouse();
            if (!MousyBetaCommands.CanAid(_relic.Owner, target)) return;
            MousyBetaCommandAction.Request(_relic, MousyBetaCommand.Aid, target!.NetId);
            _aidArmed = false;
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>识别未重复且不含修饰键的菜单按键。入参为键事件和许可，返回是否切换，不主动抛出异常。</summary>
    internal static bool ShouldToggleMenu(InputEventKey key, bool allowed) => allowed && key.Pressed
        && !key.Echo && key.Keycode == Key.Tab && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed
        && !key.ShiftPressed;

    /// <summary>查找鼠标所在的原版队友头像。无入参，返回玩家或空，不主动抛出异常。</summary>
    private static Player? AvatarAtMouse() => FindAvatar(NGame.Instance);

    /// <summary>递归检查原版头像命中区域。入参为节点，返回目标玩家或空，不主动抛出异常。</summary>
    private static Player? FindAvatar(Node? node)
    {
        if (node == null) return null;
        if (node is NMultiplayerPlayerState { Hitbox: not null } avatar && avatar.IsVisibleInTree()
            && avatar.Hitbox.GetGlobalRect().HasPoint(avatar.Hitbox.GetGlobalMousePosition())) return avatar.Player;
        foreach (var child in node.GetChildren())
        {
            var found = FindAvatar(child);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>退出战斗时释放指令栏。无入参、无返回值，不主动抛出异常。</summary>
    private void RemoveBar()
    {
        if (GodotObject.IsInstanceValid(_bar)) { _bar!.Suspend(); _bar.Hide(); _bar.QueueFree(); }
        _bar = null;
        _relic = null;
        _aidArmed = false;
    }

    /// <summary>根节点释放时终止本模组选择并释放界面。无入参、无返回值，不主动抛出异常。</summary>
    public override void _ExitTree()
    {
        MousyBetaChoiceScope.CancelAll();
        RemoveBar();
        MousyBetaCommandAction.ClearLocalState();
        if (ReferenceEquals(_instance, this)) _instance = null;
    }
}
