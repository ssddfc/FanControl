# Read-only EC battery probe for MECHREVO (P916F-PTL).
# Reads EC RAM through the standard ACPI EC command 0x80 (READ_EC) plus two
# read-only vendor commands (E7/11 mode, D5/12 curve flag). NO EC write is
# performed by this script.
# Requires: administrator + inpoutx64 service running.
# ASCII only: Windows PowerShell 5.1 misreads UTF-8 without BOM (PITFALLS P-02).
param(
    [int]$Start = 0x0700,
    [int]$End = 0x0800,
    [ValidateSet('pm2', 'acpi')]
    [string]$Port = 'pm2',
    [switch]$NoDump,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    $arg = '-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
    if ($PSBoundParameters.ContainsKey('Start')) { $arg += ' -Start ' + $Start }
    if ($PSBoundParameters.ContainsKey('End')) { $arg += ' -End ' + $End }
    if ($PSBoundParameters.ContainsKey('Port')) { $arg += ' -Port ' + $Port }
    if ($NoDump) { $arg += ' -NoDump' }
    if ($Force) { $arg += ' -Force' }
    Write-Host 'Requesting administrator rights (inpoutx64 requires elevation)...'
    try {
        $p = Start-Process -FilePath 'powershell.exe' -ArgumentList $arg -Verb RunAs -Wait -PassThru
        exit $p.ExitCode
    }
    catch {
        Write-Host ('Elevation failed: ' + $_.Exception.Message)
        exit 1
    }
}

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'artifacts\ec-battery-probe'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
$report = Join-Path $outDir ('ec-probe-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.txt')
$lines = New-Object 'System.Collections.Generic.List[string]'
$script:exitCode = 0

function Emit([string]$text) {
    Write-Host $text
    [void]$lines.Add($text)
}

function Save-Report {
    [IO.File]::WriteAllLines($report, $lines, (New-Object System.Text.UTF8Encoding($false)))
}

function Read-Stable([int]$address, [int]$count) {
    $values = @()
    for ($i = 0; $i -lt $count; $i++) {
        $values += [int][EcProbeNative]::ReadRam([uint16]$address)
    }
    return ($values -join ' ')
}

$cs = @'
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class EcProbeNative
{
    private static ushort _dataPort = 0x68;
    private static ushort _cmdPort = 0x6C;
    private const byte Ibf = 0x02;
    private const byte Obf = 0x01;
    private const uint IoctlRead = 0x9C402004;
    private const uint IoctlWrite = 0x9C402008;
    private static IntPtr _h;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int ret, IntPtr ov);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);

    public static void Open(ushort dataPort, ushort cmdPort)
    {
        _dataPort = dataPort;
        _cmdPort = cmdPort;
        _h = CreateFileW("\\\\.\\inpoutx64", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
        if (_h == IntPtr.Zero || _h == new IntPtr(-1))
        {
            throw new InvalidOperationException("open \\\\.\\inpoutx64 failed (Win32=" + Marshal.GetLastWin32Error() + ")");
        }
    }

    public static void Close()
    {
        if (_h != IntPtr.Zero && _h != new IntPtr(-1)) { CloseHandle(_h); }
        _h = IntPtr.Zero;
    }

    private static byte ReadPort(ushort port)
    {
        byte[] input = BitConverter.GetBytes(port);
        byte[] output = new byte[1];
        int ret;
        if (!DeviceIoControl(_h, IoctlRead, input, 2, output, 1, out ret, IntPtr.Zero))
        {
            throw new InvalidOperationException("read port 0x" + port.ToString("X") + " failed (Win32=" + Marshal.GetLastWin32Error() + ")");
        }
        return output[0];
    }

    private static void WritePort(ushort port, byte value)
    {
        byte[] input = new byte[3];
        BitConverter.GetBytes(port).CopyTo(input, 0);
        input[2] = value;
        byte[] output = new byte[16];
        int ret;
        if (!DeviceIoControl(_h, IoctlWrite, input, 3, output, 16, out ret, IntPtr.Zero))
        {
            throw new InvalidOperationException("write port 0x" + port.ToString("X") + " failed (Win32=" + Marshal.GetLastWin32Error() + ")");
        }
    }

    private static byte WaitIbfClear()
    {
        DateTime start = DateTime.UtcNow;
        while (true)
        {
            byte status = ReadPort(_cmdPort);
            if (status == 0xFF) { throw new InvalidOperationException("EC status 0xFF (not ready)"); }
            if ((status & Ibf) == 0) { return status; }
            if ((DateTime.UtcNow - start).TotalMilliseconds > 1000) { throw new InvalidOperationException("EC IBF timeout"); }
            Thread.Sleep(1);
        }
    }

    private static void WaitObfSet()
    {
        DateTime start = DateTime.UtcNow;
        while (true)
        {
            byte status = ReadPort(_cmdPort);
            if (status == 0xFF) { throw new InvalidOperationException("EC status 0xFF (not ready)"); }
            if ((status & Obf) != 0) { return; }
            if ((DateTime.UtcNow - start).TotalMilliseconds > 1000) { throw new InvalidOperationException("EC OBF timeout"); }
            Thread.Sleep(1);
        }
    }

    public static void Initialize()
    {
        byte status = WaitIbfClear();
        if ((status & Obf) != 0) { ReadPort(_dataPort); }
    }

    // Standard ACPI EC READ_EC (0x80): command, address low, address high, data.
    public static byte ReadRam(ushort address)
    {
        WaitIbfClear();
        WritePort(_cmdPort, 0x80);
        WaitIbfClear();
        WritePort(_dataPort, (byte)(address & 0xFF));
        WaitIbfClear();
        WritePort(_dataPort, (byte)(address >> 8));
        WaitObfSet();
        return ReadPort(_dataPort);
    }

    // Read-only vendor command: command byte + one parameter byte, returns data byte.
    public static byte VendorRead(byte command, byte parameter)
    {
        WaitIbfClear();
        WritePort(_cmdPort, command);
        WaitIbfClear();
        WritePort(_dataPort, parameter);
        WaitObfSet();
        return ReadPort(_dataPort);
    }
}

public static class PowerProbe
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    public static string Describe()
    {
        SystemPowerStatus s;
        if (!GetSystemPowerStatus(out s)) { return "GetSystemPowerStatus failed"; }
        string ac = s.ACLineStatus == 1 ? "on-line" : (s.ACLineStatus == 0 ? "off-line" : "unknown");
        string pct = s.BatteryLifePercent == 255 ? "unknown" : s.BatteryLifePercent.ToString() + "%";
        string charging = ((s.BatteryFlag & 8) != 0) ? "charging" : "not-charging";
        string noBattery = ((s.BatteryFlag & 128) != 0) ? " (no battery)" : string.Empty;
        return "ac=" + ac + " battery=" + pct + " " + charging + noBattery;
    }
}
'@

Add-Type -TypeDefinition $cs

try {
    Emit ('EC battery probe  ' + (Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))
    Emit ('host=' + $env:COMPUTERNAME + ' user=' + [Environment]::UserName + ' admin=True')

    $running = Get-Process -Name 'FanControl' -ErrorAction SilentlyContinue
    if ($running -and -not $Force) {
        Emit 'FanControl.exe is running. Exit the tray app first (tray -> Quit) to avoid EC contention.'
        Emit 'Rerun with -Force to ignore this check.'
        $script:exitCode = 2
        Save-Report
        Emit ('Report: ' + $report)
        exit 2
    }

    Emit ('Battery/AC: ' + [PowerProbe]::Describe())
    Emit ('EC interface: ' + $Port + $(if ($Port -eq 'acpi') { ' (status 0x66 / data 0x62)' } else { ' (status 0x6C / data 0x68)' }))

    if ($Port -eq 'acpi') {
        [EcProbeNative]::Open(0x62, 0x66)
    }
    else {
        [EcProbeNative]::Open(0x68, 0x6C)
    }
    Emit 'inpoutx64: opened'
    [EcProbeNative]::Initialize()
    Emit 'EC handshake: ok'

    if ($Port -eq 'pm2') {
        try {
            $mode = [EcProbeNative]::VendorRead(0xE7, 0x11)
            Emit ('vendor E7/11 (thermal mode)  = 0x' + $mode.ToString('X2'))
        }
        catch { Emit ('vendor E7/11 failed: ' + $_.Exception.Message) }

        try {
            $flag = [EcProbeNative]::VendorRead(0xD5, 0x12)
            Emit ('vendor D5/12 (curve flag)    = 0x' + $flag.ToString('X2'))
        }
        catch { Emit ('vendor D5/12 failed: ' + $_.Exception.Message) }
    }

    Emit ''
    Emit ('0x07B9 charge-limit candidate (5 reads): ' + (Read-Stable 0x07B9 5))
    Emit ('0x07C3 limit-enable  candidate (5 reads): ' + (Read-Stable 0x07C3 5))

    $limit = [int][EcProbeNative]::ReadRam(0x07B9)
    $enable = [int][EcProbeNative]::ReadRam(0x07C3)
    $limitPlausible = ($limit -ge 60 -and $limit -le 100)
    $enableBit = (($enable -band 0x04) -ne 0)

    Emit ''
    Emit ('Interpretation: 0x07B9 = ' + $limit + '  plausible(60..100)=' + $limitPlausible)
    Emit ('Interpretation: 0x07C3 = 0x' + $enable.ToString('X2') + '  bit2(0x04)=' + $enableBit)

    if (-not $NoDump) {
        Emit ''
        Emit ('EC RAM dump 0x' + $Start.ToString('X4') + ' .. 0x' + $End.ToString('X4'))
        for ($base = $Start; $base -le $End; $base += 16) {
            $row = '0x' + $base.ToString('X4') + ':'
            for ($offset = 0; $offset -lt 16; $offset++) {
                $address = $base + $offset
                if ($address -gt $End) { break }
                try {
                    $b = [int][EcProbeNative]::ReadRam([uint16]$address)
                    $row += ' ' + $b.ToString('X2')
                }
                catch {
                    $row += ' ??'
                }
            }
            Emit $row
        }
    }

    Emit ''
    Emit 'NOTE: read-only probe (EC command 0x80 + read-only vendor commands E7/11, D5/12). No EC write performed.'
}
catch {
    Emit ('FAILED: ' + $_.Exception.Message)
    $script:exitCode = 1
}
finally {
    try { [EcProbeNative]::Close() } catch { }
    Save-Report
    Emit ('Report: ' + $report)
}

exit $script:exitCode
