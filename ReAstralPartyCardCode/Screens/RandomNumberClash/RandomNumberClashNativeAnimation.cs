// 用途：采样已归档的原生拼点动作，恢复本机视觉，不访问玩法随机数、联机状态或声音。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Godot;

namespace ReAstralPartyMod.ReAstralPartyCardCode.Screens.RandomNumberClash;

/// <summary>对单个拼点节点应用原动作；调用方拥有播放时序、数字纹理、声音及释放生命周期。</summary>
internal sealed class RandomNumberClashNativeAnimation
{
    private const string ResourcePath = "res://ReAstralPartyMod/vfx/random_number_clash/timelines.json";
    private const double Epsilon = 1e-8;
    private static readonly Lazy<SourceData> Source = new(ReadSource);
    private readonly Dictionary<string, Target> _targets = new();

    /// <summary>绑定场景中的原始目标，并捕获不会随采样累积的静态变换。</summary>
    /// <param name="point">已经实例化的独立 point.tscn 根节点。</param>
    public RandomNumberClashNativeAnimation(Node2D point)
    {
        foreach (var descriptor in Source.Value.Targets)
        {
            var node = point.GetNode<Control>(descriptor.Path);
            _targets.Add(descriptor.Id, new Target(node, descriptor.Position, descriptor.Size,
                descriptor.Pivot, descriptor.Anchor, node.Scale, node.Modulate.A, node.Visible));
        }
    }

    /// <summary>取得原有限动作的结束秒数；无限尾段只保留到同条时间线最后的有限端点。</summary>
    public static double Length(string animation) => GetAnimation(animation).Length;

    /// <summary>按本机秒数应用一条动画，仅写入其拥有的属性；同帧多条动画按调用顺序覆盖。</summary>
    /// <param name="animation">ShowDiceEffect、PointChange 或 MaxPoint。</param>
    /// <param name="elapsed">相对此动画起点的本机秒数；超出部分停在有限端点。</param>
    /// <remarks>先应用 ShowDiceEffect，再应用 PointChange 或 MaxPoint。MaxPoint 的玩法触发条件由调用方确定。</remarks>
    public void Apply(string animation, double elapsed)
    {
        if (!double.IsFinite(elapsed)) throw new ArgumentOutOfRangeException(nameof(elapsed));
        var timeline = GetAnimation(animation);
        var time = Math.Clamp(elapsed, 0, timeline.Length);
        var writes = new Dictionary<(string Target, int Type), Sample>();
        foreach (var action in timeline.Actions)
        {
            if (action.Type is 9 or 11 || time + Epsilon < action.Start) continue;
            var sample = Evaluate(action, time);
            var key = (action.Target, action.Type);
            // 归档同样按最后写入时刻、原条目顺序解决无限尾段与后续动作的同属性竞争。
            if (!writes.TryGetValue(key, out var previous) || sample.WrittenAt > previous.WrittenAt + Epsilon ||
                Math.Abs(sample.WrittenAt - previous.WrittenAt) <= Epsilon && sample.Index >= previous.Index)
                writes[key] = sample;
        }
        var frames = new Dictionary<string, Frame>();
        Frame FrameFor(string id)
        {
            if (!frames.TryGetValue(id, out var frame)) frames[id] = frame = new Frame(_targets[id]);
            return frame;
        }
        foreach (var (key, value) in writes)
        {
            var frame = FrameFor(key.Target);
            frame.Fields |= 1 << key.Type;
            switch (key.Type)
            {
                case 0: frame.Position = value.Vector; break;
                case 1: frame.Size = value.Vector; break;
                case 2: frame.Scale = value.Vector; break;
                case 4: frame.Alpha = (float)value.Number; break;
                case 8: frame.Visible = value.Number != 0; break;
            }
        }
        foreach (var action in timeline.Actions)
        {
            if (action.Type != 11) continue;
            var local = time - action.Start;
            if (local < 0) continue;
            var frame = FrameFor(action.Target);
            frame.Fields |= 1;
            if (local >= action.A[1]) continue;
            var amplitude = action.A[0] * Math.Pow(1 - local / action.A[1], 2);
            var tick = (int)Math.Floor(local * 60 + Epsilon);
            frame.Position += new Vector2((float)(amplitude * ShakeSign(action.Index, tick, 0)),
                (float)(amplitude * ShakeSign(action.Index, tick, 1)));
        }
        foreach (var (id, frame) in frames) ApplyFrame(_targets[id], frame);
    }

    private static void ApplyFrame(Target target, Frame frame)
    {
        var node = target.Node;
        var size = new Vector2(Math.Max(0, frame.Size.X), Math.Max(0, frame.Size.Y));
        if ((frame.Fields & 2) != 0)
        {
            // 原件的负值是请求尺寸；沿用归档的最小零尺寸策略，不将其臆造成镜像翻转。
            node.Size = size;
            node.PivotOffset = target.Pivot * size;
        }
        if ((frame.Fields & 3) != 0)
            node.Position = frame.Position + (target.Anchor ? -target.Pivot * size :
                target.Pivot * (target.Size - size));
        if ((frame.Fields & 4) != 0) node.Scale = frame.Scale;
        if ((frame.Fields & 16) != 0)
        {
            var color = node.Modulate;
            color.A = frame.Alpha;
            node.Modulate = color;
        }
        if ((frame.Fields & 256) != 0) node.Visible = frame.Visible;
    }

    private static Sample Evaluate(ActionData action, double time)
    {
        if (!action.Tween) return MakeSample(action, action.A, action.Start);
        var elapsed = Math.Max(0, time - action.Start);
        var round = action.Duration > 0 ? (int)Math.Floor(elapsed / action.Duration) : 0;
        var end = action.Repeat < 0 ? double.PositiveInfinity :
            action.Start + action.Duration * (action.Repeat + 1);
        if (time >= end - Epsilon)
        {
            elapsed = action.Duration;
            round = Math.Max(0, action.Repeat);
        }
        else elapsed -= round * action.Duration;
        var progress = action.Duration == 0 ? 1 : elapsed / action.Duration;
        if (action.Yoyo && round % 2 == 1) progress = 1 - progress;
        var weight = Ease(action, progress);
        var values = new double[action.A.Length];
        for (var index = 0; index < values.Length; index++)
            values[index] = action.A[index] + (action.B[index] - action.A[index]) * weight;
        return MakeSample(action, values, Math.Min(time, end));
    }

    private static Sample MakeSample(ActionData action, double[] values, double writtenAt) =>
        new(values.Length > 1 ? new Vector2((float)values[0], (float)values[1]) : Vector2.Zero,
            values[0], writtenAt, action.Index);

    private static double Ease(ActionData action, double progress)
    {
        var p = Math.Clamp(progress, 0, 1);
        if (action.Ease == 5) return 1 - (1 - p) * (1 - p);
        var curve = action.Curve;
        var low = 0.0;
        var high = 1.0;
        // 自定义路径给出三次贝塞尔的横纵控制点；先反求横坐标，不能直接把时间当作曲线参数。
        for (var index = 0; index < 40; index++)
        {
            var middle = (low + high) * 0.5;
            if (Cubic(middle, curve[3], curve[5]) < p) low = middle;
            else high = middle;
        }
        return Cubic((low + high) * 0.5, curve[4], curve[6]);
    }

    private static double Cubic(double t, double a, double b)
    {
        var u = 1 - t;
        return 3 * u * u * t * a + 3 * u * t * t * b + t * t * t;
    }

    private static int ShakeSign(int index, int tick, int axis)
    {
        var value = unchecked((index + 17) * 1103515245 ^ (tick + 1) * (12345 + axis * 48271));
        return ((uint)value >> 7 & 1) != 0 ? 1 : -1;
    }

    private static AnimationData GetAnimation(string name) => Source.Value.Animations.TryGetValue(name, out var value)
        ? value : throw new ArgumentException("未知的原生拼点动画。", nameof(name));

    private static SourceData ReadSource()
    {
        using var json = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(ResourcePath));
        var targets = new List<TargetData>();
        foreach (var node in json.RootElement.GetProperty("nodes").EnumerateArray())
            targets.Add(new TargetData(node.GetProperty("id").GetString()!, node.GetProperty("path").GetString()!,
                Vector(node.GetProperty("position")), Vector(node.GetProperty("size")),
                Vector(node.GetProperty("pivot")), node.GetProperty("anchor").GetBoolean()));
        var animations = new Dictionary<string, AnimationData>();
        foreach (var timeline in json.RootElement.GetProperty("animations").EnumerateArray())
        {
            var actions = new List<ActionData>();
            var fps = timeline.GetProperty("fps").GetDouble();
            var index = 0;
            foreach (var item in timeline.GetProperty("items").EnumerateArray())
            {
                var type = item.GetProperty("actionType").GetInt32();
                if (type is not (0 or 1 or 2 or 4 or 8 or 9 or 11))
                    throw new InvalidOperationException("原生拼点出现未支持的动作。");
                var curveText = item.GetProperty("customEasePath").GetString()!;
                double[] curve = curveText.Length == 0 ? [] : Array.ConvertAll(curveText.Split(','), Parse);
                var ease = item.GetProperty("easeType").GetInt32();
                if (ease != 5 && (ease != 31 || curve.Length != 11 || curve[0] != 2))
                    throw new InvalidOperationException("原生拼点出现未支持的缓动。");
                if (item.GetProperty("path").GetString()!.Length != 0)
                    throw new InvalidOperationException("原生拼点出现归档外的运动路径。");
                actions.Add(new ActionData(index++, item.GetProperty("targetId").GetString()!, type,
                    item.GetProperty("timeFrames").GetDouble() / fps,
                    item.GetProperty("durationFrames").GetDouble() / fps,
                    item.GetProperty("tween").GetBoolean(), item.GetProperty("repeat").GetInt32(),
                    item.GetProperty("yoyo").GetBoolean(), ease, curve,
                    Values(item.GetProperty("startValue")), Values(item.GetProperty("endValue"))));
            }
            animations.Add(timeline.GetProperty("name").GetString()!,
                new AnimationData(timeline.GetProperty("lengthSeconds").GetDouble(), actions.ToArray()));
        }
        return new SourceData(targets.ToArray(), animations);
    }

    private static Vector2 Vector(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle());
    private static double Parse(string text) => text == "true" ? 1 : text == "false" ? 0 :
        double.Parse(text, CultureInfo.InvariantCulture);
    private static double[] Values(JsonElement value)
    {
        var result = new List<double>();
        foreach (var item in value.EnumerateArray()) result.Add(Parse(item.GetString()!));
        return result.ToArray();
    }

    private sealed record SourceData(TargetData[] Targets, Dictionary<string, AnimationData> Animations);
    private sealed record TargetData(string Id, string Path, Vector2 Position, Vector2 Size, Vector2 Pivot, bool Anchor);
    private sealed record Target(Control Node, Vector2 Position, Vector2 Size, Vector2 Pivot, bool Anchor,
        Vector2 Scale, float Alpha, bool Visible);
    private sealed record AnimationData(double Length, ActionData[] Actions);
    private sealed record ActionData(int Index, string Target, int Type, double Start, double Duration, bool Tween,
        int Repeat, bool Yoyo, int Ease, double[] Curve, double[] A, double[] B);
    private readonly record struct Sample(Vector2 Vector, double Number, double WrittenAt, int Index);

    private sealed class Frame(Target target)
    {
        public int Fields;
        public Vector2 Position = target.Position;
        public Vector2 Size = target.Size;
        public Vector2 Scale = target.Scale;
        public float Alpha = target.Alpha;
        public bool Visible = target.Visible;
    }
}
