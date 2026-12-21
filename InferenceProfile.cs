using System;
using System.Runtime.InteropServices;

namespace Your_Maid
{
    internal sealed class InferenceProfile
    {
        internal readonly bool Gpu;
        internal readonly bool Compact;
        internal readonly string Arguments;

        internal InferenceProfile(bool gpu, ulong totalMiB, ulong availableMiB, int logicalCpus)
        {
            Gpu = gpu;
            Compact = !gpu && (totalMiB <= 8192 || availableMiB < 5120);
            // Leave at least one logical processor free on multi-core PCs.
            int threads = Math.Max(1, Math.Min(4, logicalCpus - 1));
            Arguments = gpu
                ? "--device Vulkan0 -ngl 99 -c 4096"
                : "--device none -ngl 0 --no-kv-offload --no-op-offload --no-repack " +
                  $"-t {threads} -tb {threads} --poll 0 --poll-batch 0 " +
                  (Compact ? "-c 2048 -b 256 -ub 128" : "-c 4096");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage,
                TotalVirtual, AvailableVirtual, Extended;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        private static MemoryStatus ReadMemory()
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            return GlobalMemoryStatusEx(ref status) ? status : default(MemoryStatus);
        }

        internal static InferenceProfile Detect(bool gpu)
        {
            var memory = ReadMemory();
            return new InferenceProfile(gpu, memory.TotalPhysical >> 20, memory.AvailablePhysical >> 20,
                Environment.ProcessorCount);
        }

        internal static bool UnderPressure()
        {
            var memory = ReadMemory();
            return memory.TotalPhysical != 0 && (memory.AvailablePhysical >> 20) < 768;
        }
    }
}
