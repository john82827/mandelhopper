// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace Mandelhopper.Backends.OpenCl;

internal static class OpenClProgramCompiler
{
    // NVVM performs deeply recursive optimization on the caller's native stack.
    // A .NET pool thread can exhaust its stack inside clBuildProgram, terminating
    // Rhino before managed exception handling can run. Reserve space only for
    // compilation; shader text, options and binary cache identities stay intact.
    internal const int NvidiaStackBytes = 64 * 1024 * 1024;

    internal static int Run(string vendor, Func<int> compile)
    {
        if (!vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            return compile();

        int result = 0;
        ExceptionDispatchInfo? failure = null;
        var worker = new Thread(() =>
        {
            try { result = compile(); }
            catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
        }, NvidiaStackBytes) { IsBackground = true, Name = "Mandelhopper NVIDIA compiler" };
        worker.Start();
        // Keep program/context alive and the existing per-program build gate held
        // until the native call has returned, including cache fallback builds.
        worker.Join();
        failure?.Throw();
        return result;
    }
}
