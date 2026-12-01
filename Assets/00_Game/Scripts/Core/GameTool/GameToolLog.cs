using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Bắt log Unity từ lúc khởi động (kể cả khi chưa mở tool) để xem trong tab Log.</summary>
public static class GameToolLog
{
    public const int MaxEntries = 600;

    public struct Entry
    {
        public LogType Type;
        public string Message;
        public string Stack;
        public string Time;
    }

    private static readonly List<Entry> entries = new();

    public static IReadOnlyList<Entry> Entries => entries;
    public static int LogCount { get; private set; }
    public static int WarnCount { get; private set; }
    public static int ErrorCount { get; private set; }
    public static bool Paused { get; set; }
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        entries.Clear();
        LogCount = WarnCount = ErrorCount = 0;
        Paused = false;
        Version = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    private static string Now() => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    private static void OnLog(string message, string stack, LogType type)
    {
        if (Paused) return;

        if (type == LogType.Warning) WarnCount++;
        else if (type == LogType.Log) LogCount++;
        else ErrorCount++;

        if (entries.Count >= MaxEntries) entries.RemoveAt(0);

        entries.Add(new Entry { Type = type, Message = message, Stack = stack, Time = Now() });
        Version++;
    }

    public static void Clear()
    {
        entries.Clear();
        LogCount = WarnCount = ErrorCount = 0;
        Version++;
    }

    public static string Format(Entry entry)
    {
        string tag = entry.Type == LogType.Warning ? "W" : entry.Type == LogType.Log ? "I" : "E";
        return $"[{entry.Time}] {tag} {entry.Message}";
    }
}
