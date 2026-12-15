using System;

// 本檔只用 BCL（離線測試直接編這個檔）。
namespace PixelPerfect;

internal static class JobMigration
{
    /// <summary>7.0 前的職業陣列長度（全部＋20 個職業）。</summary>
    internal const int LegacyLength = 21;

    /// <summary>
    /// 21 格 → 23 格：插入 VPR（14）與 PCT（21），原 14..19 搬到 15..20、原 20（BLU）搬到 22。
    /// 其他長度原樣返回（交給 NormalizeJobs 補或截）；不改傳入的陣列。
    /// </summary>
    internal static bool[] MigrateJobs21To23(bool[] jobs)
    {
        if (jobs.Length != LegacyLength) return jobs;

        var migrated = new bool[LegacyLength + 2];
        Array.Copy(jobs, 0, migrated, 0, 14);
        Array.Copy(jobs, 14, migrated, 15, 6);
        migrated[22] = jobs[20];
        return migrated;
    }

    /// <summary>
    /// 匯入字串的一個圖形。<paramref name="hadJobsBoolKey"/> 為否＝pre-v4 字串（只有 Job 欄，Job 是 21 格的索引）；
    /// 這時反序列化留下的是初始式（全部），改由 Job 重建。回傳值仍要經 NormalizeJobs。
    /// </summary>
    internal static bool[]? ForImport(bool[]? jobsBool, bool hadJobsBoolKey, int job)
    {
        if (!hadJobsBoolKey)
        {
            if (job <= 0 || job >= LegacyLength) return jobsBool;

            var legacy = new bool[LegacyLength];
            legacy[job] = true;
            return MigrateJobs21To23(legacy);
        }

        return jobsBool == null ? null : MigrateJobs21To23(jobsBool);
    }
}

/// <summary>設定何時寫檔。內容沒變就不寫；「檢查點」才比對內容，避免每幀序列化。</summary>
internal static class SaveSchedule
{
    /// <summary>設定視窗開著時，每隔這麼多幀檢查一次。</summary>
    internal const int PeriodicFrames = 100;

    internal const int NotGrabbed = -1;

    internal static bool IsCheckpoint(bool wasConfigOpen, bool configOpen, int wasGrabbed, int grabbed, int framesSinceCheck)
    {
        var configClosed = wasConfigOpen && !configOpen;
        var pointReleased = wasGrabbed != NotGrabbed && grabbed == NotGrabbed;
        var periodic = configOpen && framesSinceCheck > PeriodicFrames;
        return configClosed || pointReleased || periodic;
    }

    internal static bool HasChanged(string snapshot, string? lastSavedSnapshot)
    {
        return !string.Equals(snapshot, lastSavedSnapshot, StringComparison.Ordinal);
    }
}
