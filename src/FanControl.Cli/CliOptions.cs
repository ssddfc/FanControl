using System.Globalization;

namespace FanControl.Cli;

/// <summary>命令行解析结果；默认值与拆分前 Program.cs 中的局部变量一致。</summary>
internal sealed record CliOptions
{
    public string? OutPath { get; init; }

    public bool Json { get; init; }

    public bool Confirmed { get; init; }

    public int Raw { get; init; } = 120;

    public int Seconds { get; init; } = 4;

    public int RpmTarget { get; init; } = 4000;

    public int Duration { get; init; } = 120;

    public int MicDevice { get; init; }

    public bool ListDevices { get; init; }

    public string CsvPath { get; init; } = string.Empty;

    public string Profile { get; init; } = string.Empty;

    public string ProfileName { get; init; } = string.Empty;

    /// <summary>方案类型：curve（默认）或 fixed。</summary>
    public string Kind { get; init; } = "curve";

    public string Points { get; init; } = "40:1500,55:3000,70:5500,85:7000,100:7163";

    public double Pl1 { get; init; } = 30;

    public double Pl2 { get; init; } = 38;

    public int PlSeconds { get; init; } = 8;

    public int LimitPercent { get; init; } = 80;

    public string Values { get; init; } = "30,60,90,120,150,180,193";

    public int StallFrom { get; init; } = 3000;

    public int StallTo { get; init; } = 600;

    public int StallStep { get; init; } = 200;

    public int StallHold { get; init; } = 5;

    public int BurstSeconds { get; init; } = 2;

    public int IntervalSeconds { get; init; } = 10;

    public static CliOptions Parse(string[] args)
    {
        string? outPath = null;
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--out")
            {
                outPath = args[i + 1];
            }
        }

        int raw = 120;
        int seconds = 4;
        int rpmTarget = 4000;
        int duration = 120;
        int micDevice = 0;
        int stallFrom = 3000;
        int stallTo = 600;
        int stallStep = 200;
        int stallHold = 5;
        int burstSeconds = 2;
        int intervalSeconds = 10;
        bool listDevices = args.Contains("--list");
        string csvPath = string.Empty;
        string profile = string.Empty;
        string profileName = string.Empty;
        string kind = "curve";
        string points = "40:1500,55:3000,70:5500,85:7000,100:7163";
        double pl1 = 30;
        double pl2 = 38;
        int plSeconds = 8;
        int limitPercent = 80;
        bool confirmed = args.Contains("--yes");
        string values = "30,60,90,120,150,180,193";
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--raw" && int.TryParse(args[i + 1], out int parsedRaw))
            {
                raw = parsedRaw;
            }

            if (args[i] == "--seconds" && int.TryParse(args[i + 1], out int parsedSeconds))
            {
                seconds = parsedSeconds;
            }

            if (args[i] == "--values")
            {
                values = args[i + 1];
            }

            if (args[i] == "--rpm" && int.TryParse(args[i + 1], out int parsedRpm))
            {
                rpmTarget = parsedRpm;
            }

            if (args[i] == "--duration" && int.TryParse(args[i + 1], out int parsedDuration))
            {
                duration = parsedDuration;
            }

            if (args[i] == "--csv")
            {
                csvPath = args[i + 1];
            }

            if (args[i] == "--profile")
            {
                profile = args[i + 1];
            }

            if (args[i] == "--name")
            {
                profileName = args[i + 1];
            }

            if (args[i] == "--kind")
            {
                kind = args[i + 1];
            }

            if (args[i] == "--points")
            {
                points = args[i + 1];
            }

            if (args[i] == "--pl1" && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedPl1))
            {
                pl1 = parsedPl1;
            }

            if (args[i] == "--pl2" && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedPl2))
            {
                pl2 = parsedPl2;
            }

            if (args[i] == "--pl-seconds" && int.TryParse(args[i + 1], out int parsedPlSeconds))
            {
                plSeconds = parsedPlSeconds;
            }

            if (args[i] == "--limit" && int.TryParse(args[i + 1], out int parsedLimit))
            {
                limitPercent = parsedLimit;
            }

            if (args[i] == "--device" && int.TryParse(args[i + 1], out int parsedDevice))
            {
                micDevice = parsedDevice;
            }

            if (args[i] == "--from" && int.TryParse(args[i + 1], out int parsedFrom))
            {
                stallFrom = parsedFrom;
            }

            if (args[i] == "--to" && int.TryParse(args[i + 1], out int parsedTo))
            {
                stallTo = parsedTo;
            }

            if (args[i] == "--step" && int.TryParse(args[i + 1], out int parsedStep))
            {
                stallStep = parsedStep;
            }

            if (args[i] == "--hold" && int.TryParse(args[i + 1], out int parsedHold))
            {
                stallHold = parsedHold;
            }

            if (args[i] == "--burst" && int.TryParse(args[i + 1], out int parsedBurst))
            {
                burstSeconds = parsedBurst;
            }

            if (args[i] == "--interval" && int.TryParse(args[i + 1], out int parsedInterval))
            {
                intervalSeconds = parsedInterval;
            }
        }

        return new CliOptions
        {
            OutPath = outPath,
            Json = args.Contains("--json"),
            Confirmed = confirmed,
            Raw = raw,
            Seconds = seconds,
            RpmTarget = rpmTarget,
            Duration = duration,
            MicDevice = micDevice,
            ListDevices = listDevices,
            CsvPath = csvPath,
            Profile = profile,
            ProfileName = profileName,
            Kind = kind,
            Points = points,
            Pl1 = pl1,
            Pl2 = pl2,
            PlSeconds = plSeconds,
            LimitPercent = limitPercent,
            Values = values,
            StallFrom = stallFrom,
            StallTo = stallTo,
            StallStep = stallStep,
            StallHold = stallHold,
            BurstSeconds = burstSeconds,
            IntervalSeconds = intervalSeconds,
        };
    }
}
