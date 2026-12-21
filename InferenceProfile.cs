using System;
using System.Runtime.InteropServices;

namespace Your_Maid
{
    internal sealed class InferenceProfile
    {
        internal readonly Performance Mode;
        internal readonly bool Gpu;
        internal readonly bool Compact;
        internal readonly string Arguments;

        internal InferenceProfile(bool gpu, ulong totalMiB, ulong availableMiB, int logicalCpus,
            Performance mode = Performance.Balanced)
        {
            Mode = mode;
            Gpu = gpu;
            bool lowMemory = !gpu && (totalMiB <= 8192 || availableMiB < 5120);
            Compact = lowMemory || mode == Performance.Eco;
            int cap = mode == Performance.Eco ? 2 : mode == Performance.High ? 8 : 4;
            int threads = Math.Max(1, Math.Min(cap, logicalCpus - 1));
            string limits = mode == Performance.Eco ? "-c 2048 -b 128 -ub 64"
                : lowMemory ? "-c 2048 -b 256 -ub 128"
                : mode == Performance.High ? "-c 8192 -b 2048 -ub 512"
                : "-c 4096 -b 512 -ub 256";
            string device = gpu ? "--device Vulkan0 -ngl 99"
                : "--device none -ngl 0 --no-kv-offload --no-op-offload --no-repack --poll 0 --poll-batch 0";
            Arguments = $"{device} -t {threads} -tb {threads} {limits}";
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

        internal static InferenceProfile Detect(bool gpu, Performance mode)
        {
            var memory = ReadMemory();
            return new InferenceProfile(gpu, memory.TotalPhysical >> 20, memory.AvailablePhysical >> 20,
                Environment.ProcessorCount, mode);
        }

        internal static bool UnderPressure()
        {
            var memory = ReadMemory();
            return memory.TotalPhysical != 0 && (memory.AvailablePhysical >> 20) < 768;
        }
    }
}
