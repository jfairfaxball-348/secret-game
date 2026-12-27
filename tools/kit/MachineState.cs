using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SecretGame.Kit;

/// <summary>Reports what this machine is and what state it is in. Prints nothing that identifies its owner.</summary>
internal static unsafe class MachineState
{
    private static readonly Guid Lid = new("ba3e0f4d-b817-4094-a2d1-d56379e6a0f3");
    private static readonly Guid Display = new("6fe69556-704a-47a0-8f24-c28d936fda47");
    private static int _lid = -1, _display = -1;

    public static int Print()
    {
        using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        Console.WriteLine($"processor: {cpu?.GetValue("ProcessorNameString")?.ToString()?.Trim()}, {Environment.ProcessorCount} threads");

        byte* memory = stackalloc byte[64];
        *(uint*)memory = 64;
        if (Native.GlobalMemoryStatusEx(memory))
            Console.WriteLine($"memory: {*(ulong*)(memory + 8) / 1073741824.0:F1} GB, {*(ulong*)(memory + 16) / 1073741824.0:F1} GB free");

        const string adapters = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        using var video = Registry.LocalMachine.OpenSubKey(adapters);
        foreach (string id in video?.GetSubKeyNames().Where(k => k.Length == 4 && k.All(char.IsDigit)) ?? [])
        {
            using var key = video!.OpenSubKey(id);
            if (key?.GetValue("DriverDesc") is not string description) continue;
            string size = key.GetValue("HardwareInformation.qwMemorySize") is long bytes ? $", {bytes / 1073741824.0:F1} GB" : "";
            Console.WriteLine($"graphics: {description}{size}, driver {key.GetValue("DriverVersion")}");
        }

        Console.WriteLine($"in use: {InUse(1000):P0} of the processor at this moment");
        Console.WriteLine($"system: Windows {Environment.OSVersion.Version}, runtime {RuntimeInformation.FrameworkDescription}");
        var disk = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!);
        Console.WriteLine($"disk: {disk.AvailableFreeSpace / 1073741824.0:F0} GB free");
        ReadLidAndDisplay();
        Console.WriteLine($"lid: {(_lid switch { 0 => "closed", 1 => "open", _ => "unknown" })}");
        Console.WriteLine($"display: {(_display switch { 0 => "off", 1 => "on", 2 => "dimmed", _ => "unknown" })}, " +
            $"{Native.GetSystemMetrics(80)} monitor(s), main {Native.GetSystemMetrics(0)}x{Native.GetSystemMetrics(1)}");

        byte* power = stackalloc byte[12];
        if (Native.GetSystemPowerStatus(power))
            Console.WriteLine($"power: {(power[0] == 1 ? "mains" : "battery")}, {(power[2] <= 100 ? $"{power[2]}% charged" : "no battery")}");
        return 0;
    }

    /// <summary>How much of the processor is used at this moment by everything together, 0 to 1.</summary>
    public static float InUse(int milliseconds)
    {
        Native.GetSystemTimes(out long idle, out long kernel, out long user);
        Thread.Sleep(milliseconds);
        Native.GetSystemTimes(out long idleThen, out long kernelThen, out long userThen);
        long all = kernelThen - kernel + userThen - user;
        return all > 0 ? 1f - (idleThen - idle) / (float)all : 0f;
    }

    /// <summary>What to say if something else is at work while time is to be measured, or null. The player may use this machine for other things, and nobody but them may stop those.</summary>
    public static string? Busy() => InUse(500) is > 0.15f and var used ? $"CAREFUL: something else was already using {used:P0} of the processor. These times mean nothing." : null;

    /// <summary>Blanks the screen the way an idle timeout does. Any key or mouse movement brings it back. Changes no setting.</summary>
    public static int TurnDisplayOff()
    {
        Native.SendMessageTimeout(0xFFFF, 0x0112, 0xF170, 2, 2, 2000, out _);
        Thread.Sleep(1500);
        ReadLidAndDisplay();
        Console.WriteLine($"display: {(_display == 0 ? "off" : "still on")}");
        return _display == 0 ? 0 : 1;
    }

    private static void ReadLidAndDisplay()
    {
        delegate* unmanaged<nint, uint, nint, uint> callback = &OnPower;
        var recipient = new Native.NotifyParameters { Callback = (nint)callback };
        // Registering delivers the current value straight away.
        Native.PowerSettingRegisterNotification(Lid, 2, recipient, out _);
        Native.PowerSettingRegisterNotification(Display, 2, recipient, out _);
        for (int i = 0; i < 20 && (_lid < 0 || _display < 0); i++) Thread.Sleep(50);
    }

    [UnmanagedCallersOnly]
    private static uint OnPower(nint context, uint type, nint setting)
    {
        if (setting == 0) return 0;
        Guid which = *(Guid*)setting;
        int value = *(int*)(setting + 20);
        if (which == Lid) _lid = value;
        else if (which == Display) _display = value;
        return 0;
    }
}
