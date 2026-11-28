using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShaTalk.Models;

namespace ShaTalk.Services;

public sealed class ChatStorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _chatsFilePath;
    private readonly string _capturesRoot;

    public ChatStorageService(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _chatsFilePath = Path.Combine(dataDirectory, "chats.json");
        _capturesRoot = Path.Combine(dataDirectory, "captures");
        Directory.CreateDirectory(_capturesRoot);
    }

    public string GetDailyCaptureDirectory()
    {
        string dayDir = Path.Combine(_capturesRoot, DateTime.Now.ToString("yyyy-MM-dd"));
        Directory.CreateDirectory(dayDir);
        return dayDir;
    }

    public List<ChatSession> LoadSessions()
    {
        try
        {
            if (File.Exists(_chatsFilePath))
            {
                string json = File.ReadAllText(_chatsFilePath);
                var list = JsonSerializer.Deserialize<List<ChatSession>>(json, JsonOptions);
                if (list != null)
                    return list.OrderByDescending(c => c.UpdatedAt).ToList();
            }
        }
        catch
        {
            // Ignore malformed storage and start clean
        }

        return new List<ChatSession>();
    }

    public void SaveSessions(IEnumerable<ChatSession> sessions)
    {
        try
        {
            var ordered = sessions.OrderByDescending(c => c.UpdatedAt).ToList();
            string json = JsonSerializer.Serialize(ordered, JsonOptions);
            File.WriteAllText(_chatsFilePath, json);
        }
        catch
        {
            // Best-effort persistence
        }
    }

    public void ClearAll(IEnumerable<ChatSession> sessions)
    {
        SaveSessions(Array.Empty<ChatSession>());
    }
}
