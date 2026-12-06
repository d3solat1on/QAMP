using System.Diagnostics;
using System.Windows.Threading;

namespace QAMP.Services;

public static class MemoryOptimizer
{
    private static int _isOptimizing;

    public static void RunAsync(Dispatcher dispatcher)
    {
        dispatcher.BeginInvoke(new Action(() =>
        {
            if (Interlocked.Exchange(ref _isOptimizing, 1) != 0) return;

            _ = Task.Run(() =>
            {
                try
                {
                    GC.Collect(1, GCCollectionMode.Optimized);
                    GC.WaitForPendingFinalizers();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"MemoryOptimizer Error: {ex.Message}");
                }
                finally
                {
                    Volatile.Write(ref _isOptimizing, 0);
                }
            });
        }), DispatcherPriority.ApplicationIdle);
    }
}