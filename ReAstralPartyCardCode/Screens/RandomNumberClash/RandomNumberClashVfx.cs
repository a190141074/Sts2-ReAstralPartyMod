// 用途：在战斗界面中上方播放单方原版拼点及数字转移；仅持有本机视觉节点。
using System;
using System.Threading.Tasks;
using Godot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

/// <summary>挂在战斗特效容器中，独立管理每次拼点的动画和可结束等待。</summary>
internal sealed partial class RandomNumberClashVfx : Control
{
    private const string AssetRoot = "res://ReAstralPartyMod/vfx/random_number_clash/";
    private const float PointScale = 0.6f;
    private const float LandScale = 0.46f;
    private static readonly Vector2 DigitSize = new(61, 129);
    private readonly RandomNumberClashSequence _sequence;
    private readonly bool _isMaximum;
    private readonly bool _specialEffects;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Node2D[] _points = [];
    private TextureRect[] _movies = [];
    private TextureRect[] _flyingDigits = [];
    private RandomNumberClashNativeAnimation[] _animations = [];
    private AnimationPlayer[] _normalEffects = [];
    private AnimationPlayer[] _normalNumbers = [];
    private AudioStreamPlayer? _sound;
    private Texture2D[] _movieFrames = [];
    private double _elapsed;
    private bool _revealed;
    private bool _built;

    public Task Completion => _completion.Task;

    public RandomNumberClashVfx(int value, int minimumDigits = 2) : this(value, minimumDigits, false, false)
    {
    }

    /// <summary>显式创建备用特殊拼点；正常出牌使用两参数构造，不按结果数值自动切换。</summary>
    public RandomNumberClashVfx(int value, int minimumDigits, bool isMaximum) : this(value, minimumDigits, isMaximum, true)
    {
    }

    private RandomNumberClashVfx(int value, int minimumDigits, bool isMaximum, bool specialEffects)
    {
        _sequence = new RandomNumberClashSequence(value, minimumDigits, specialEffects);
        _isMaximum = isMaximum;
        _specialEffects = specialEffects;
        Name = "RandomNumberClash";
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = false;
        ZIndex = 30;
    }

    public override void _Ready()
    {
        try
        {
            if (Size == Vector2.Zero && GetParent() is Control parent)
                Size = parent.Size;
            if (Size.X <= 0 || Size.Y <= 0)
                throw new InvalidOperationException("展示卡面的实际尺寸无效。");
            BuildPoints();
            BuildSound();
            _built = true;
            RenderAt(0);
        }
        catch (Exception exception)
        {
            // _Ready 由 Godot 调用，错误通过同一个等待交给外层视觉降级处理。
            SetProcess(false);
            _completion.TrySetException(exception);
        }
    }

    private void BuildPoints()
    {
        var scene = ResourceLoader.Load<PackedScene>(AssetRoot + "point.tscn")
                    ?? throw new InvalidOperationException("原版拼点场景未导出。");
        var shader = ResourceLoader.Load<Shader>(AssetRoot + "digits/sdf.gdshader")
                     ?? throw new InvalidOperationException("原版数字的 SDF 着色器缺失。");
        var material = new ShaderMaterial { Shader = shader };
        _movieFrames = new Texture2D[6];
        for (var frame = 0; frame < _movieFrames.Length; frame++)
            _movieFrames[frame] = ResourceLoader.Load<Texture2D>(
                $"{AssetRoot}textures/Common_Internal/bczmcf-{frame:000}.png");
        var count = _sequence.Digits.Length;
        _points = new Node2D[count];
        _movies = new TextureRect[count];
        _flyingDigits = new TextureRect[count];
        _animations = new RandomNumberClashNativeAnimation[count];
        _normalEffects = new AnimationPlayer[count];
        _normalNumbers = new AnimationPlayer[count];
        for (var index = 0; index < count; index++)
        {
            var point = scene.Instantiate<Node2D>();
            point.Name = $"Point{index}";
            point.Scale = Vector2.One * PointScale;
            point.Position = StartCenter(index) - Vector2.One * (80 * PointScale);
            AddChild(point);
            _points[index] = point;
            _movies[index] = point.GetNode<TextureRect>("Targets/n32_valm/Movie");
            var texture = ResourceLoader.Load<Texture2D>(
                $"{AssetRoot}digits/digit_{_sequence.Digits[index]}.tres");
            var digit = CreateDigit("Digit", texture, material);
            point.GetNode<Control>("Targets/n38_org7/n51_a90c").AddChild(digit);
            // 原最大点数有独立闪影字层，必须使用本次结果，不能沿用原件写死的 6。
            var maxHost = point.GetNode<Control>("Targets/n38_org7/n40_sagb");
            var maxDigit = CreateDigit("MaxDigit", texture, material);
            maxDigit.Position = (maxHost.Size - DigitSize) * 0.5f;
            maxHost.AddChild(maxDigit);
            var flying = CreateDigit($"FlyingDigit{index}", texture, material);
            flying.PivotOffset = DigitSize * 0.5f;
            flying.Visible = false;
            AddChild(flying);
            _flyingDigits[index] = flying;
            var effects = point.GetNode<AnimationPlayer>("AnimationPlayer");
            effects.Active = false;
            if (_specialEffects)
                _animations[index] = new RandomNumberClashNativeAnimation(point);
            else
            {
                // 正常拼点恢复 0.6.189 已确认的双时间线，不启用特殊动作采样。
                _normalEffects[index] = effects;
                var numbers = new AnimationPlayer { Name = "NumberAnimation", RootNode = new NodePath(".."), Active = false };
                point.AddChild(numbers);
                numbers.AddAnimationLibrary("", effects.GetAnimationLibrary(""));
                _normalNumbers[index] = numbers;
            }
        }
    }

    /// <summary>原件每次揭示播放一条声音；两个数位共用，避免同一提示叠加两次。</summary>
    private void BuildSound()
    {
        var stream = ResourceLoader.Load<AudioStreamWav>(AssetRoot +
            (_isMaximum ? "audio/max_point.wav" : "audio/point_change.wav"))
            ?? throw new InvalidOperationException("原版拼点音效未导出。");
        _sound = new AudioStreamPlayer { Name = "PointChangeSound", Stream = stream, Bus = "SFX" };
        AddChild(_sound);
    }

    private static TextureRect CreateDigit(string name, Texture2D texture, Material material) => new()
    {
        Name = name, Texture = texture, Material = material, Size = DigitSize,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        // 所有字形使用同一图集像素比例；不能把较窄的 1、3 等单独放大以填满显示框。
        StretchMode = TextureRect.StretchModeEnum.KeepCentered,
        MouseFilter = MouseFilterEnum.Ignore
    };

    private Vector2 StartCenter(int index) => new(
        Size.X * 0.5f + (index - (_sequence.Digits.Length - 1) * 0.5f) * 108, -72);

    private Vector2 LandCenter(int index) => new(
        Size.X * 0.5f + (index - (_sequence.Digits.Length - 1) * 0.5f) * 28, Size.Y * 0.45f);

    public override void _Process(double delta)
    {
        if (!_built || _completion.Task.IsCompleted) return;
        try
        {
            _elapsed += delta;
            RenderAt(_elapsed);
        }
        catch (Exception exception)
        {
            SetProcess(false);
            _completion.TrySetException(exception);
        }
    }

    /// <summary>将同一有限时序应用到真实节点，所有插值只依赖本机显示时间。</summary>
    private void RenderAt(double elapsed)
    {
        if (!_built) return;
        var frame = _sequence.Sample(elapsed);
        var rolling = frame.Stage == ClashStage.Rolling;
        var revealing = frame.Stage == ClashStage.Revealing;
        var transferring = frame.Stage == ClashStage.Transferring;
        var landed = frame.Stage is ClashStage.Settled or ClashStage.Fading;
        if (elapsed >= RandomNumberClashSequence.RollEnd && frame.Stage != ClashStage.Complete && !_revealed)
        {
            _revealed = true;
            _sound!.Play();
            if (!_specialEffects)
            {
                foreach (var player in _normalEffects) player.Play("ShowDiceEffect");
                foreach (var player in _normalNumbers) player.Play("PointChange");
            }
        }
        for (var index = 0; index < _points.Length; index++)
        {
            var point = _points[index];
            point.Visible = rolling || revealing || transferring;
            point.Modulate = new Color(1, 1, 1, transferring ? 1 - (float)frame.Progress : 1);
            _movies[index].GetParent<Control>().Visible = rolling;
            _movies[index].Texture = _movieFrames[frame.MovieFrame];
            var group = point.GetNode<Control>("Targets/n38_org7");
            if (!_specialEffects)
            {
                group.Visible = revealing;
                group.GetNode<Control>("n51_a90c").Visible = revealing;
                if (revealing)
                {
                    _normalEffects[index].Seek(frame.Progress * _normalEffects[index].GetAnimation("ShowDiceEffect").Length, true);
                    _normalNumbers[index].Seek(Math.Min((elapsed - RandomNumberClashSequence.RollEnd) * 1.5,
                        _normalNumbers[index].GetAnimation("PointChange").Length), true);
                }
            }
            else if (revealing)
            {
                var localTime = elapsed - RandomNumberClashSequence.RollEnd;
                // 完整采样原动作与自定义缓动，不压缩时长，也不覆盖原轨道的显隐。
                _animations[index].Apply("ShowDiceEffect", localTime);
                _animations[index].Apply(_isMaximum ? "MaxPoint" : "PointChange", localTime);
            }
            else group.Visible = false;
            var flying = _flyingDigits[index];
            flying.Visible = transferring || landed;
            if (!flying.Visible) continue;
            var progress = transferring ? (float)frame.Progress : 1;
            var eased = progress * progress * (3 - 2 * progress);
            var center = StartCenter(index).Lerp(LandCenter(index), eased);
            center.Y -= Mathf.Sin(progress * Mathf.Pi) * 42;
            flying.Position = center - flying.PivotOffset;
            var scale = Mathf.Lerp(PointScale, LandScale, eased);
            if (frame.Stage == ClashStage.Settled)
                scale *= 1 + Mathf.Sin((float)frame.Progress * Mathf.Pi) * 0.12f;
            flying.Scale = Vector2.One * scale;
            flying.Modulate = new Color(1, 1, 1, frame.Stage == ClashStage.Fading ? 1 - (float)frame.Progress : 1);
        }
        if (frame.Stage == ClashStage.Complete)
        {
            SetProcess(false);
            _completion.TrySetResult();
        }
    }

    public override void _ExitTree()
    {
        // 退出战斗或容器释放时立即唤醒等待，不能让出牌结算挂住。
        SetProcess(false);
        if (GodotObject.IsInstanceValid(_sound)) _sound!.Stop();
        _completion.TrySetResult();
    }
}
