using System.Diagnostics;
using Godot;

public partial class TraversalHost
{
    private ContentReview? _contentReview;

    private void BeginContentReview(string[] args)
    {
        if (_normalCampaign && _evidence is not null && args.Contains("--content-review"))
            _contentReview = new();
    }

    // Mide el mismo recorrido de partida en ambos montajes. El reloj de campo excluye los
    // diálogos del frontend y el coste por tick no incluye el render ni las entradas de prueba.
    private sealed class ContentReview
    {
        private readonly long _start = Stopwatch.GetTimestamp();
        private long _before;
        private long _allocated;
        private long _bytes;
        private long _ticks;
        private int _count;
        private string? _lastMap;

        public void Loaded() =>
            GD.Print($"CONTENT_LOAD ms={Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F1}");

        public void Ready(string map)
        {
            _lastMap = map;
            GD.Print($"FIELD_READY map={map} fieldMs={Stopwatch.GetElapsedTime(_start).TotalMilliseconds:F1} " +
                $"startupMs={Time.GetTicksMsec()} workingSet={System.Environment.WorkingSet} heap={GC.GetTotalMemory(false)}");
        }

        public void BeforeStep()
        {
            _allocated = GC.GetAllocatedBytesForCurrentThread();
            _before = Stopwatch.GetTimestamp();
        }

        public void AfterStep(string map)
        {
            long elapsed = Stopwatch.GetTimestamp() - _before;
            _bytes += GC.GetAllocatedBytesForCurrentThread() - _allocated;
            _ticks += elapsed;
            _count++;
            if (map == _lastMap)
                return;

            GD.Print($"FIELD_CROSS from={_lastMap} to={map} commitMs={1000.0 * elapsed / Stopwatch.Frequency:F3}");
            _lastMap = map;
        }

        public void Report()
        {
            if (_count > 0)
                GD.Print($"FIELD_TICKS count={_count} bytesPerTick={_bytes / _count} " +
                    $"meanMs={1000.0 * _ticks / Stopwatch.Frequency / _count:F4}");
        }
    }
}
