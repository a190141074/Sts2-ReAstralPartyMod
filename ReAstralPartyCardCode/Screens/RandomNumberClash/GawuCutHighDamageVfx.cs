// 用途：按原始30帧与5秒时长播放Vfight_115_02，逐帧解码无损WebP并及时释放上一纹理。
// 生命周期：挂在战斗特效容器；脱树必须唤醒等待，不能让退出战斗挂起原出牌流程。
using Godot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

internal sealed partial class GawuCutHighDamageVfx : CanvasLayer
{
    internal const int FrameCount = 150;
    internal const int FramesPerSecond = 30;
    internal const double Duration = 5.0;
    internal const string AssetRoot = "res://ReAstralPartyMod/vfx/gawu_cut_high_damage/frames/";
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TextureRect? _display;
    private ImageTexture? _texture;
    private double _elapsed;
    private int _currentFrame = -1;
    private bool _firstProcess = true;

    public Task Completion => _completion.Task;

    public GawuCutHighDamageVfx()
    {
        Name = "GawuCutHighDamage";
        Layer = 20;
    }

    public override void _Ready()
    {
        try
        {
            _display = new TextureRect
            {
                Name = "Movie",
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            };
            AddChild(_display);
            _display.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            RenderAt(0);
        }
        catch (Exception exception) { Fail(exception); }
    }

    public override void _Process(double delta)
    {
        // 节点可能在当前帧中途创建，首次delta包含创建前的时间，不能跳过影片开头。
        if (_firstProcess)
        {
            _firstProcess = false;
            return;
        }
        _elapsed += delta;
        RenderSafely(_elapsed);
    }

    private void RenderSafely(double elapsed)
    {
        try { RenderAt(elapsed); }
        catch (Exception exception) { Fail(exception); }
    }

    private void Fail(Exception exception)
    {
        SetProcess(false);
        _completion.TrySetException(exception);
    }

    /// <summary>按原时间采样，150帧全部保留；正常播放卡顿时按时钟追到当前位置，不延长原片。</summary>
    internal void RenderAt(double elapsed)
    {
        if (_completion.Task.IsCompleted) return;
        if (elapsed >= Duration)
        {
            SetProcess(false);
            _completion.TrySetResult();
            return;
        }
        var frame = Math.Clamp((int)Math.Floor(Math.Max(0, elapsed) * FramesPerSecond), 0, FrameCount - 1);
        if (frame == _currentFrame) return;
        var path = $"{AssetRoot}{frame + 1:000000}.webp.bytes";
        // 原始WebP按字节导出，绕过纹理导入的透明边缘修整，保持源RGBA完全一致。
        var data = Godot.FileAccess.GetFileAsBytes(path);
        using var image = new Image();
        if (data.Length == 0 || image.LoadWebpFromBuffer(data) != Error.Ok)
            throw new InvalidOperationException($"高伤害演出帧无法读取：{path}");
        var texture = ImageTexture.CreateFromImage(image);
        _display!.Texture = texture;
        // 每个实例只保留当前纹理，不能预载150张全分辨率图像或共享可被释放的纹理。
        _texture?.Dispose();
        _texture = texture;
        _currentFrame = frame;
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_display)) _display!.Texture = null;
        _texture?.Dispose();
        _texture = null;
        _completion.TrySetResult();
    }
}
