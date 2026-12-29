using System.Runtime.CompilerServices;
using Bunit;

namespace VitalSync.Web.Tests;

internal static class WaitTimeout
{
    [ModuleInitializer]
    internal static void AllowForBusyBuildMachines() => BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(10);
}
