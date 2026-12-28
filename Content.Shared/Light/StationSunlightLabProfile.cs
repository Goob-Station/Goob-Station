// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Globalization;
using Robust.Shared.ContentPack;
using Robust.Shared.Profiling;
using Robust.Shared.Utility;

namespace Content.Shared.Light;

/// <summary>Reads completed engine profile groups without file IO during a timed run.</summary>
public sealed class StationSunlightLabProfile(ProfManager profiler, bool server)
{
    public const string ServerGroup = "Sunlight lab server update";
    public const string PanelGroup = "Sunlight lab solar panel";
    public const string SnapshotCounter = "Sunlight lab snapshot";
    public const string DrawGroup = "Sunlight lab client draw";
    public const string GpuFrameId = "Sunlight lab GPU source frame";
    public const string GpuFrameTime = "Sunlight lab GPU frame ns";
    public const string GpuMaskTime = "Sunlight lab GPU masks ns";
    public const string GpuCompositeTime = "Sunlight lab GPU composite ns";

    private readonly List<Row> _rows = new();
    private readonly Dictionary<long, (double Frame, double Mask, double Composite)> _gpu = new();
    private long _cursor = profiler.Buffer.IndexWriteOffset;

    public bool LostSamples { get; private set; }

    public void Read(bool readCpu = true)
    {
        var buffer = profiler.Buffer;
        var first = buffer.IndexWriteOffset - buffer.IndexBuffer.LongLength;
        if (_cursor < first)
        {
            LostSamples = true;
            _cursor = first;
        }

        var frameId = profiler.GetStringIdx("Start Frame");
        var tickId = profiler.GetStringIdx("Tick");
        var frameGroup = profiler.GetStringIdx("Frame");
        var renderGroup = profiler.GetStringIdx("Render");
        var swapGroup = profiler.GetStringIdx("Swap buffers");
        var solarGroup = profiler.GetStringIdx(server ? ServerGroup : DrawGroup);
        var panelGroup = profiler.GetStringIdx(PanelGroup);
        var snapshotId = profiler.GetStringIdx(SnapshotCounter);
        var gpuFrameId = profiler.GetStringIdx(GpuFrameId);
        var gpuFrameTime = profiler.GetStringIdx(GpuFrameTime);
        var gpuMaskTime = profiler.GetStringIdx(GpuMaskTime);
        var gpuCompositeTime = profiler.GetStringIdx(GpuCompositeTime);

        while (_cursor < buffer.IndexWriteOffset)
        {
            ref var index = ref buffer.Index(_cursor++);
            if (index.Type != ProfIndexType.Frame)
                continue;

            if (index.StartPos < buffer.LogWriteOffset - buffer.LogBuffer.LongLength)
            {
                LostSamples = true;
                continue;
            }

            long frame = -1;
            long tick = -1;
            long gpuFrame = -1;
            double total = 0, render = 0, swap = 0, sunlight = 0, panel = 0, gpuTotal = 0, gpuMasks = 0;
            var snapshot = false;
            for (var i = index.StartPos; i < index.EndPos; i++)
            {
                ref var entry = ref buffer.Log(i);
                if (entry.Type == ProfLogType.Value)
                {
                    var id = entry.Value.StringId;
                    if (id == frameId)
                        frame = entry.Value.Value.Int64;
                    else if (id == tickId)
                        tick = entry.Value.Value.Int64;
                    else if (id == snapshotId)
                        snapshot = true;
                    else if (id == gpuFrameId)
                        gpuFrame = entry.Value.Value.Int64;
                    else if (id == gpuFrameTime)
                        gpuTotal = entry.Value.Value.Int64 * 1e-6;
                    else if (id == gpuMaskTime)
                        gpuMasks = entry.Value.Value.Int64 * 1e-6;
                    else if (id == gpuCompositeTime && gpuFrame >= 0)
                        _gpu[gpuFrame] = (gpuTotal, gpuMasks, entry.Value.Value.Int64 * 1e-6);
                    continue;
                }

                if (entry.Type != ProfLogType.GroupEnd || entry.GroupEnd.Value.Type != ProfValueType.TimeAllocSample)
                    continue;

                var group = entry.GroupEnd.StringId;
                var value = entry.GroupEnd.Value.TimeAllocSample.Time * 1000d;
                if (group == solarGroup)
                    sunlight += value;
                else if (group == panelGroup)
                    panel += value;
                else if (group == tickId && server && tick >= 0)
                {
                    if (readCpu)
                        _rows.Add(new Row(tick, value, sunlight, panel, snapshot));
                    sunlight = 0d;
                    panel = 0d;
                    snapshot = false;
                    tick = -1;
                }
                else if (group == frameGroup)
                    total = value;
                else if (group == renderGroup)
                    render = value;
                else if (group == swapGroup)
                    swap = value;
            }

            if (!server && readCpu && frame >= 0 && render > 0)
                _rows.Add(new Row(frame, Math.Max(0d, total - swap), sunlight, Math.Max(0d, render - swap), false));
        }
    }

    public int Save(IWritableDirProvider data, ResPath path)
    {
        using var output = data.OpenWriteText(path);
        if (server)
        {
            output.WriteLine("tick,tick_cpu_ms,sunlight_cpu_ms,panel_coverage_cpu_ms,rebuilt");
            foreach (var row in _rows)
                output.WriteLine($"{row.Id},{Number(row.Total)},{Number(row.Sunlight)},{Number(row.Other)},{(row.Snapshot ? 1 : 0)}");
        }
        else
        {
            output.WriteLine("frame,frame_cpu_ms,sunlight_cpu_ms,render_cpu_ms,frame_gpu_ms,sunlight_masks_gpu_ms,sunlight_composite_gpu_ms");
            foreach (var row in _rows)
            {
                var gpu = _gpu.TryGetValue(row.Id, out var sample)
                    ? $"{Number(sample.Frame)},{Number(sample.Mask)},{Number(sample.Composite)}"
                    : ",,";
                output.WriteLine($"{row.Id},{Number(row.Total)},{Number(row.Sunlight)},{Number(row.Other)},{gpu}");
            }
        }

        return _rows.Count;
    }

    private static string Number(double value) => value.ToString("F6", CultureInfo.InvariantCulture);

    private readonly record struct Row(long Id, double Total, double Sunlight, double Other, bool Snapshot);
}
