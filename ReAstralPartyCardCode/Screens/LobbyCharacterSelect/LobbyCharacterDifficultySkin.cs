// 用途：仅为原生难度数字及说明应用星引擎字体，不改动难度状态、富文本或输入。
// 生命周期：按选角页保存局部字体覆盖；房间清理或页面退出时完整恢复，重复挂载不重复订阅。
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.LobbyCharacterSelect;

internal sealed class LobbyCharacterDifficultySkin
{
    private static readonly ConditionalWeakTable<NCharacterSelectScreen, LobbyCharacterDifficultySkin> Instances = new();
    private readonly NCharacterSelectScreen _screen;
    private readonly List<FontOverride> _fonts = [];
    private readonly Font _font;
    private bool _active;
    private bool _applying;

    private LobbyCharacterDifficultySkin(NCharacterSelectScreen screen, MegaLabel level,
        MegaRichTextLabel description, Font font)
    {
        _screen = screen;
        _font = font;
        Remember(level, "font");
        foreach (var name in new[] { "normal_font", "bold_font", "italics_font", "bold_italics_font" })
            Remember(description, name);
    }

    /// <summary>只挂载到指定难度文字；原生节点或字体缺失时保留原外观，不创建替代控件。</summary>
    internal static void Attach(NCharacterSelectScreen screen)
    {
        if (!GodotObject.IsInstanceValid(screen) || screen.IsQueuedForDeletion()) return;
        if (Instances.TryGetValue(screen, out var existing))
        {
            existing.Apply();
            return;
        }
        var panel = screen.GetNodeOrNull<Control>("%AscensionPanel");
        // 0.111.1 的数字仍位于图标容器内，两个版本只匹配各自同一原生数字节点。
        var level = panel?.GetNodeOrNull<MegaLabel>("HBoxContainer/AscensionContainer/AscensionLevel")
            ?? panel?.GetNodeOrNull<MegaLabel>("HBoxContainer/AscensionIconContainer/AscensionIcon/AscensionLevel");
        var description = panel?.GetNodeOrNull<MegaRichTextLabel>("HBoxContainer/AscensionDescription/Description");
        if (level == null || description == null) return;

        LobbyCharacterDifficultySkin? skin = null;
        try
        {
            var font = LobbyCharacterTheme.PartyFont;
            if (!GodotObject.IsInstanceValid(font)) return;
            skin = new LobbyCharacterDifficultySkin(screen, level, description, font);
            Instances.Add(screen, skin);
            skin._active = true;
            level.ThemeChanged += skin.Apply;
            description.ThemeChanged += skin.Apply;
            screen.TreeExiting += skin.OnTreeExiting;
            skin.Apply();
        }
        catch (Exception exception)
        {
            skin?.Restore();
            MainFile.Logger.Warn($"[LobbyCharacterSelect] 难度字体应用失败，保留原生外观：{exception.Message}");
        }
    }

    private void Remember(Control node, string name) => _fonts.Add(new FontOverride(
        node, name, node.HasThemeFontOverride(name), node.GetThemeFont(name)));

    private void Apply()
    {
        if (!_active || _applying) return;
        _applying = true;
        try
        {
            // 原生语言或主题刷新可能重设字体；只补回目标项，避免反复触发主题变更。
            foreach (var item in _fonts)
                if (GodotObject.IsInstanceValid(item.Node) &&
                    (!item.Node.HasThemeFontOverride(item.Name) || item.Node.GetThemeFont(item.Name) != _font))
                    item.Node.AddThemeFontOverride(item.Name, _font);
        }
        finally { _applying = false; }
    }

    /// <summary>恢复原覆盖及继承关系；可由房间清理反复调用，页面复用后允许重新挂载。</summary>
    internal static void Restore(NCharacterSelectScreen screen)
    {
        if (Instances.TryGetValue(screen, out var skin)) skin.Restore();
    }

    private void OnTreeExiting() => Restore();

    private void Restore()
    {
        if (!_active) return;
        _active = false;
        Instances.Remove(_screen);
        if (GodotObject.IsInstanceValid(_screen)) _screen.TreeExiting -= OnTreeExiting;
        var previousNode = default(Control);
        foreach (var item in _fonts)
        {
            if (!GodotObject.IsInstanceValid(item.Node)) continue;
            if (item.Node != previousNode)
            {
                item.Node.ThemeChanged -= Apply;
                previousNode = item.Node;
            }
            if (item.HadOverride) item.Node.AddThemeFontOverride(item.Name, item.Original);
            else item.Node.RemoveThemeFontOverride(item.Name);
        }
        _fonts.Clear();
    }

    private readonly record struct FontOverride(Control Node, string Name, bool HadOverride, Font Original);
}
