// 用途：把原版战斗操作区连接到本机展示、原生结束回合和同步人格技能动作。
// 约束：这里只维护本机选中项与目标选择生命周期；冷却和技能资格始终读取人格模型。
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ReAstralPartyMod.ReAstralPartyCardCode.Distortion;
using ReAstralPartyMod.ReAstralPartyCardCode.Online;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics;
using ReAstralPartyMod.ReAstralPartyCardCode.Relics.PersonSkills;

namespace ReAstralPartyMod.ReAstralPartyCardCode.UI.PersonaCombatHud;

internal sealed partial class PersonaCombatHud : Control
{
    private NCombatUi? _ui;
    private PersonaCombatHudView? _view;
    private PersonaEndTurnSkin? _endSkin;
    private bool _failed;
    private double _elapsed;
    private IReadOnlyList<CooldownPersonRelicBase> _skills = [];
    private CooldownPersonRelicBase? _selected;
    private string _selectorRevision = "";
    private NTargetManager? _ownedTargetManager;
    private int _selectionGeneration;

    /// <summary>绑定原生父界面；RitsuLib 在添加节点前调用，未就绪时不会读取运行状态。</summary>
    internal void Bind(NCombatUi ui)
    {
        _ui = ui;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>按本机战斗状态刷新操作区；异常时恢复原生按钮，本场不反复重试资源初始化。</summary>
    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_elapsed < 0.1 || _failed || _ui == null) return;
        _elapsed = 0;
        try
        {
            var room = NCombatRoom.Instance;
            var player = LocalPlayer();
            if (!CombatManager.Instance.IsInProgress || room?.Ui != _ui || player?.PlayerCombatState == null)
            {
                Suspend();
                return;
            }
            if (_view == null)
            {
                // 原生选牌保存手牌索引，期间不插入或移动同级节点。
                if (_ui.Hand.IsInCardSelection) return;
                _view = new PersonaCombatHudView();
                AddChild(_view);
                _view.Skill.Pressed += SkillPressed;
                _view.Selector.ItemSelected += SelectSkill;
            }
            if (!GodotObject.IsInstanceValid(_endSkin) || !PersonaEndTurnSkin.IsApplied(_ui.EndTurnButton))
                _endSkin = PersonaEndTurnSkin.Attach(_ui.EndTurnButton);
            _view.Show();
            // 技能区使用与原生换肤按钮相同的固定锚点，不跟随位移动画或维护另一份结束按钮。
            _view.Position = _ui.EndTurnButton.Get(NEndTurnButton.PropertyName.ShowPos).AsVector2()
                - new Vector2(187 * PersonaEndTurnSkin.DisplayScale, 0);
            _view.Scale = Vector2.One * PersonaEndTurnSkin.DisplayScale;
            RefreshSkills(player);
            var language = LocManager.Instance.Language;
            var canBrowse = IsActiveScreen() && !_ui.Hand.IsInCardSelection;
            var selecting = _ownedTargetManager != null;
            var pending = _skills.Any(PersonSkillActivationAction.Pending);
            var nativeText = _endSkin.NativeText;
            var undo = CombatManager.Instance.IsPlayerReadyToEndTurn(player);
            var endText = PersonaCombatHudText.EndTurnLabel(language, player.PlayerCombatState.TurnNumber, undo, nativeText);
            var hasSkill = _selected?.HasButtonSkill == true;
            _endSkin.Refresh(endText);
            _view.Refresh(language, PersonaCombatHudText.CardCount(CardsPlayed(player), PlayLimit(player)), hasSkill,
                canBrowse && !selecting && !pending && _selected != null && PersonSkillActivationAction.CanRequest(_selected),
                _selected?.ButtonSkillCooldownRemaining ?? 0, pending);
            _view.Selector.Disabled = !canBrowse || selecting || pending;
        }
        catch (Exception error)
        {
            _failed = true;
            Suspend();
            MainFile.Logger.Error($"[PersonaCombatHud] 操作区初始化或刷新失败，已恢复原生结束回合：{error}");
        }
    }

    private static Player? LocalPlayer()
    {
        var manager = RunManager.Instance;
        return manager.DebugOnlyGetState()?.Players.FirstOrDefault(player => player.NetId == manager.NetService?.NetId);
    }

    private bool IsActiveScreen() => _ui != null && NCombatRoom.Instance is { } room && room.Ui == _ui
        && room.Mode == CombatRoomMode.ActiveCombat && ActiveScreenContext.Instance.IsCurrent(room);

    /// <summary>按稳定人格 ID 刷新本机选中项；多人格通过本机菜单切换，不修改权威资格。</summary>
    private void RefreshSkills(Player player)
    {
        _skills = player.Relics.OfType<CooldownPersonRelicBase>().Where(relic => relic.HasButtonSkill)
            .OrderBy(relic => relic.Id.ToString(), StringComparer.Ordinal).ToArray();
        if (_selected == null || !_skills.Contains(_selected))
        {
            CancelOwnedTargeting();
            _selected = _skills.FirstOrDefault();
        }
        var revision = string.Join("|", _skills.Select(relic => $"{relic.Id}:{relic.Title.GetFormattedText()}"));
        if (_selectorRevision != revision)
        {
            _view!.Selector.Clear();
            foreach (var relic in _skills) _view.Selector.AddItem(relic.Title.GetFormattedText());
            _selectorRevision = revision;
        }
        _view!.Selector.Visible = _skills.Count > 1;
        for (var index = 0; index < _skills.Count; index++)
            if (ReferenceEquals(_skills[index], _selected)) { _view.Selector.Select(index); break; }
    }

    private void SelectSkill(long index)
    {
        if (index < 0 || index >= _skills.Count || _ownedTargetManager != null) return;
        _selected = _skills[(int)index];
        _elapsed = 0.1;
    }

    private void SkillPressed() => _ = ActivateAsync();

    /// <summary>先完成本机原生目标选择再发意图；取消、离场和旧回合不会消耗技能就绪机会。</summary>
    private async Task ActivateAsync()
    {
        var relic = _selected;
        if (relic == null || _view == null || !IsActiveScreen() || _ui?.Hand.IsInCardSelection == true
            || _ownedTargetManager != null || _skills.Any(PersonSkillActivationAction.Pending)
            || !PersonSkillActivationAction.CanRequest(relic)) return;
        try
        {
            if (!PersonSkillActivationAction.RequiresTargetSelection(relic))
            {
                PersonSkillActivationAction.Request(relic, null);
                return;
            }
            var targetType = PersonSkillCatalog.GetTargetType(relic);
            if (targetType == null) return;
            var manager = NTargetManager.Instance;
            if (manager.IsInSelection) return;
            var generation = ++_selectionGeneration;
            var combat = relic.Owner.Creature.CombatState;
            var turn = relic.Owner.PlayerCombatState?.TurnNumber;
            _ownedTargetManager = manager;
            _view.Skill.Disabled = true;
            manager.StartTargeting(targetType.Value, _view.Skill, TargetMode.ClickMouseToTarget,
                () => generation != _selectionGeneration || !GodotObject.IsInstanceValid(this) || !IsInsideTree()
                    || !IsActiveScreen() || relic.Owner.Creature.CombatState != combat
                    || relic.Owner.PlayerCombatState?.TurnNumber != turn || !PersonSkillActivationAction.CanRequest(relic),
                node => TargetCreature(node) is { } creature && PersonSkillActivationAction.IsLegalTarget(relic, creature));
            var selectedNode = await manager.SelectionFinished();
            // 原生完成任务可能同步唤醒 continuation；此时它尚未清空选择模式，不能再次调用 CancelTargeting。
            if (ReferenceEquals(_ownedTargetManager, manager)) _ownedTargetManager = null;
            if (generation != _selectionGeneration || !GodotObject.IsInstanceValid(this) || !IsInsideTree()
                || !IsActiveScreen() || relic.Owner.Creature.CombatState != combat
                || relic.Owner.PlayerCombatState?.TurnNumber != turn || !PersonSkillActivationAction.CanRequest(relic)) return;
            if (TargetCreature(selectedNode) is { } target && PersonSkillActivationAction.IsLegalTarget(relic, target))
                PersonSkillActivationAction.Request(relic, target);
        }
        catch (Exception error)
        {
            MainFile.Logger.Error($"[PersonaCombatHud] 人格技能目标选择失败：{error}");
        }
        finally
        {
            // 只取消本操作区仍拥有的选择，不能结束后来由其他界面创建的选择。
            CancelOwnedTargeting();
            _elapsed = 0.1;
        }
    }

    private static Creature? TargetCreature(Node? node) => node switch
    {
        NCreature creature => creature.Entity,
        NMultiplayerPlayerState avatar => avatar.Player.Creature,
        _ => null
    };

    /// <summary>读取与原生出牌限制一致的战斗历史，独立人格技能没有普通出牌记录。</summary>
    internal static int CardsPlayed(Player player) => CombatManager.Instance.History.CardPlaysStarted
        .Count(entry => entry.CardPlay.Player == player && entry.HappenedThisTurn(player.Creature.CombatState));

    /// <summary>读取已核对的真实限制；同一玩家同时有限制时展示最小上限，不探测或调用玩法 Hook。</summary>
    internal static int? PlayLimit(Player player)
    {
        int? limit = null;
        if (player.PlayerCombatState?.Hand.Cards.OfType<Normality>().Any() == true) limit = 3;
        foreach (var choker in player.Relics.OfType<VelvetChoker>())
            limit = Math.Min(limit ?? int.MaxValue, choker.DynamicVars.Cards.IntValue);
        if (player.RunState is RunState run && FinalArenaSeriesHelper.HasComponent(run, FinalArenaDistortionComponent.Overload)
            && run.Modifiers.OfType<FinalArenaDistortionComponentModifier>().Any())
        {
            // 对照 FinalArenaDistortionComponentModifier 的 OverloadMaxCardsPerTurn，当前规则固定为九张。
            limit = Math.Min(limit ?? int.MaxValue, 9);
        }
        return limit;
    }

    private void CancelOwnedTargeting()
    {
        _selectionGeneration++;
        var manager = _ownedTargetManager;
        _ownedTargetManager = null;
        if (GodotObject.IsInstanceValid(manager) && manager!.IsInSelection) manager.CancelTargeting();
    }

    /// <summary>离场时还原原生显示属性，关闭本机菜单及尚未入队的目标选择。</summary>
    private void Suspend()
    {
        CancelOwnedTargeting();
        if (GodotObject.IsInstanceValid(_view))
        {
            _view!.Hide();
            _view.Selector.GetPopup().Hide();
        }
        if (GodotObject.IsInstanceValid(_endSkin)) _endSkin!.Restore();
        _endSkin = null;
    }

    /// <inheritdoc />
    public override void _ExitTree() => Suspend();
}
