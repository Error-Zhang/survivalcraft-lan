using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Engine;

/// <summary>
/// 记录引擎和游戏热路径的耗时。实例本身只保存一次计时，指标注册表由引擎统一管理。
/// </summary>
public struct Profiler : IDisposable
{
    /// <summary>
    /// 一个命名计时指标的累计数据。
    /// </summary>
    public sealed class Metric
    {
        readonly object m_sync = new();
        readonly RunningAverage m_averageHitCount = new(5f);
        readonly RunningAverage m_averageTime = new(5f);
        int m_hitCount;
        long m_totalTicks;
        long m_maxTicks;

        internal Metric(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public int HitCount
        {
            get => Volatile.Read(ref m_hitCount);
        }

        public long TotalTicks
        {
            get => Volatile.Read(ref m_totalTicks);
        }

        public long MaxTicks
        {
            get => Volatile.Read(ref m_maxTicks);
        }

        public float AverageHitCount
        {
            get
            {
                lock (m_sync)
                {
                    return m_averageHitCount.Value;
                }
            }
        }

        public float AverageTime
        {
            get
            {
                lock (m_sync)
                {
                    return m_averageTime.Value;
                }
            }
        }

        internal void Record(long ticks)
        {
            Interlocked.Add(ref m_totalTicks, ticks);
            Interlocked.Increment(ref m_hitCount);
            while (true)
            {
                long current = Volatile.Read(ref m_maxTicks);
                if (current >= ticks || Interlocked.CompareExchange(ref m_maxTicks, ticks, current) == current)
                {
                    return;
                }
            }
        }

        internal void Sample()
        {
            int hitCount = Interlocked.Exchange(ref m_hitCount, 0);
            long totalTicks = Interlocked.Exchange(ref m_totalTicks, 0L);
            Interlocked.Exchange(ref m_maxTicks, 0L);
            lock (m_sync)
            {
                float elapsedSeconds = totalTicks / (float)Stopwatch.Frequency;
                m_averageHitCount.AddSample(hitCount);
                m_averageTime.AddSample(elapsedSeconds);
            }
        }

        internal (long TotalTicks, float AverageHitCount, float AverageTime) ReadSnapshot()
        {
            float averageHitCount;
            float averageTime;
            lock (m_sync)
            {
                averageHitCount = m_averageHitCount.Value;
                averageTime = m_averageTime.Value;
            }
            return (Volatile.Read(ref m_totalTicks), averageHitCount, averageTime);
        }
    }

    static readonly object s_registrySync = new();
    static readonly Dictionary<string, Metric> s_metrics = new(StringComparer.Ordinal);
    static Metric[] s_sortedMetrics = [];
    static int s_maxNameLength;
    static bool s_sortNeeded;
    static int s_enabled = 1;

    Metric m_metric;
    long m_startTicks;

    public static bool Enabled
    {
        get => Volatile.Read(ref s_enabled) != 0;
        set => Volatile.Write(ref s_enabled, value ? 1 : 0);
    }

    public static int MaxNameLength => Volatile.Read(ref s_maxNameLength);

    public static ReadOnlyList<Metric> Metrics
    {
        get
        {
            lock (s_registrySync)
            {
                if (s_sortNeeded)
                {
                    Array.Sort(s_sortedMetrics, static (left, right) => string.CompareOrdinal(left.Name, right.Name));
                    s_sortNeeded = false;
                }

                return new ReadOnlyList<Metric>(s_sortedMetrics.ToArray());
            }
        }
    }

    public Profiler(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        m_metric = null;
        m_startTicks = 0L;

        if (!Enabled)
        {
            return;
        }

        lock (s_registrySync)
        {
            if (!s_metrics.TryGetValue(name, out m_metric))
            {
                m_metric = new Metric(name);
                s_metrics.Add(name, m_metric);
                s_sortedMetrics = [.. s_sortedMetrics, m_metric];
                s_sortNeeded = true;
                UpdateMaximumNameLength(name.Length);
            }
        }

        m_startTicks = Stopwatch.GetTimestamp();
    }

    public void Dispose()
    {
        if (m_metric is null)
        {
            return;
        }

        m_metric.Record(Stopwatch.GetTimestamp() - m_startTicks);
        m_metric = null;
    }

    public static void Sample()
    {
        foreach (Metric metric in Metrics)
        {
            metric.Sample();
        }
    }

    public static void ReportAverage(Metric metric, StringBuilder text)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(text);
        (_, float averageHitCount, float averageTime) = metric.ReadSnapshot();
        int nameWidth = MaxNameLength + 2;
        int startLength = text.Length;
        text.Append(metric.Name);
        text.Append('.', Math.Max(1, nameWidth - text.Length + startLength));
        AppendFixed(text, averageHitCount, "F2");
        text.Append("x");
        text.Append('.', Math.Max(1, nameWidth + 9 - text.Length + startLength));
        FormatTimeSimple(text, averageTime);
    }

    public static void ReportFrame(Metric metric, StringBuilder text)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(text);
        (long totalTicks, _, _) = metric.ReadSnapshot();
        int nameWidth = MaxNameLength + 2;
        int startLength = text.Length;
        text.Append(metric.Name);
        text.Append('.', Math.Max(1, nameWidth - text.Length + startLength));
        FormatTimeSimple(text, totalTicks / (float)Stopwatch.Frequency);
    }

    public static void ReportAverage(StringBuilder text)
    {
        foreach (Metric metric in Metrics)
        {
            ReportAverage(metric, text);
            text.Append('\n');
        }
    }

    public static void ReportFrame(StringBuilder text)
    {
        foreach (Metric metric in Metrics)
        {
            ReportFrame(metric, text);
            text.Append('\n');
        }
    }

    public static void FormatTimeSimple(StringBuilder text, float time)
    {
        AppendFixed(text, time * 1000f, "F3");
        text.Append("ms");
    }

    public static void FormatTime(StringBuilder text, float time)
    {
        if (time >= 1f)
        {
            AppendFixed(text, time, "F2");
            text.Append("s");
        }
        else if (time >= 0.1f)
        {
            AppendFixed(text, time * 1000f, "F0");
            text.Append("ms");
        }
        else if (time >= 0.01f)
        {
            AppendFixed(text, time * 1000f, "F1");
            text.Append("ms");
        }
        else if (time >= 0.001f)
        {
            AppendFixed(text, time * 1000f, "F2");
            text.Append("ms");
        }
        else if (time >= 0.0001f)
        {
            AppendFixed(text, time * 1000000f, "F0");
            text.Append("us");
        }
        else if (time >= 1E-05f)
        {
            AppendFixed(text, time * 1000000f, "F1");
            text.Append("us");
        }
        else if (time >= 1E-06f)
        {
            AppendFixed(text, time * 1000000f, "F2");
            text.Append("us");
        }
        else if (time >= 1E-07f)
        {
            AppendFixed(text, time * 1E+09f, "F0");
            text.Append("ns");
        }
        else if (time >= 1E-08f)
        {
            AppendFixed(text, time * 1E+09f, "F1");
            text.Append("ns");
        }
        else
        {
            AppendFixed(text, time * 1E+09f, "F2");
            text.Append("ns");
        }
    }

    static void UpdateMaximumNameLength(int length)
    {
        while (true)
        {
            int current = Volatile.Read(ref s_maxNameLength);
            if (current >= length || Interlocked.CompareExchange(ref s_maxNameLength, length, current) == current)
            {
                return;
            }
        }
    }

    static void AppendFixed(StringBuilder text, float value, ReadOnlySpan<char> format)
    {
        if (float.IsFinite(value) && MathF.Abs(value) > 1E+19f)
        {
            text.Append("NumberTooLarge");
            return;
        }

        Span<char> buffer = stackalloc char[32];
        if (value == 0f)
        {
            value = 0f;
        }
        if (!value.TryFormat(buffer, out int length, format, CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException("Profiler number exceeded the formatting buffer.");
        }
        text.Append(buffer[..length]);
    }
}
