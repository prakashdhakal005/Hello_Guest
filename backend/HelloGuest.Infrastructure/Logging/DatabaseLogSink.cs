using System.Text.Json;
using System.Threading.Channels;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace HelloGuest.Infrastructure.Logging;

public sealed class DatabaseLogSink : ILogEventSink, IAsyncDisposable, IDisposable
{
    private static readonly string[] SensitiveKeys =
        ["password", "token", "secret", "authorization", "cookie", "key", "signature"];

    private readonly Channel<SystemLog> _channel;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _workerTask;
    private IServiceScopeFactory? _scopeFactory;
    private int _pendingCount;

    public DatabaseLogSink()
    {
        _channel = Channel.CreateBounded<SystemLog>(new BoundedChannelOptions(2000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        _workerTask = Task.Run(ProcessQueueAsync);
    }

    public void AttachScopeFactory(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public void Emit(LogEvent logEvent)
    {
        if (logEvent.Properties.TryGetValue("SourceContext", out var scVal))
        {
            var sc = scVal.ToString().Trim('"');
            if ((sc.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
                 sc.StartsWith("Npgsql", StringComparison.Ordinal)) &&
                logEvent.Level < LogEventLevel.Warning)
            {
                return;
            }
        }

        var entry = new SystemLog
        {
            TimestampUtc = logEvent.Timestamp.UtcDateTime,
            Level = logEvent.Level.ToString(),
            Message = Truncate(logEvent.RenderMessage(), 4000) ?? string.Empty,
            Exception = logEvent.Exception?.ToString(),
            SourceContext = Truncate(GetStringProp(logEvent, "SourceContext"), 256),
            EventName = Truncate(GetStringProp(logEvent, "EventName"), 128),
            TraceId = Truncate(GetStringProp(logEvent, "TraceId"), 64),
            RequestPath = Truncate(GetStringProp(logEvent, "RequestPath"), 512),
            StatusCode = GetIntProp(logEvent, "StatusCode"),
            RestaurantId = GetGuidProp(logEvent, "RestaurantId"),
            UserId = GetGuidProp(logEvent, "UserId"),
            PropertiesJson = SerializeProperties(logEvent.Properties)
        };

        if (_channel.Writer.TryWrite(entry))
        {
            Interlocked.Increment(ref _pendingCount);
        }
    }

    public async Task FlushAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref _pendingCount) > 0 && _scopeFactory is not null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }
    }

    private async Task ProcessQueueAsync()
    {
        var batch = new List<SystemLog>(50);
        try
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                if (!await _channel.Reader.WaitToReadAsync(_cts.Token))
                {
                    break;
                }

                // Wait briefly for ServiceProvider attachment during host boot
                while (_scopeFactory is null && !_cts.Token.IsCancellationRequested)
                {
                    await Task.Delay(100, _cts.Token);
                }

                while (batch.Count < 50 && _channel.Reader.TryRead(out var item))
                {
                    batch.Add(item);
                }

                if (batch.Count > 0 && _scopeFactory is not null)
                {
                    await WriteBatchAsync(batch);
                    Interlocked.Add(ref _pendingCount, -batch.Count);
                    batch.Clear();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"DatabaseLogSink error: {ex.Message}");
        }
    }

    private async Task WriteBatchAsync(List<SystemLog> batch)
    {
        try
        {
            using var scope = _scopeFactory!.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SystemLogs.AddRange(batch);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"DatabaseLogSink batch write failed: {ex.Message}");
        }
    }

    private static string? GetStringProp(LogEvent e, string name) =>
        e.Properties.TryGetValue(name, out var v) ? v.ToString().Trim('"') : null;

    private static int? GetIntProp(LogEvent e, string name) =>
        e.Properties.TryGetValue(name, out var v) && int.TryParse(v.ToString(), out var i) ? i : null;

    private static Guid? GetGuidProp(LogEvent e, string name) =>
        e.Properties.TryGetValue(name, out var v) && Guid.TryParse(v.ToString().Trim('"'), out var g) ? g : null;

    private static string? SerializeProperties(IReadOnlyDictionary<string, LogEventPropertyValue> props)
    {
        var dict = new Dictionary<string, string>();
        foreach (var (key, value) in props)
        {
            if (key is "SourceContext" or "EventName" or "TraceId" or "RequestPath" or "StatusCode" or "RestaurantId" or "UserId")
            {
                continue;
            }

            if (SensitiveKeys.Any(s => key.Contains(s, StringComparison.OrdinalIgnoreCase)))
            {
                dict[key] = "[REDACTED]";
            }
            else
            {
                dict[key] = value.ToString().Trim('"');
            }
        }

        return dict.Count == 0 ? null : JsonSerializer.Serialize(dict);
    }

    private static string? Truncate(string? value, int maxLen) =>
        value is null ? null : (value.Length <= maxLen ? value : value[..maxLen]);

    public void Dispose()
    {
        _channel.Writer.TryComplete();
        _cts.Cancel();
        try { _workerTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _cts.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        _channel.Writer.TryComplete();
        await _cts.CancelAsync();
        try { await _workerTask.WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
        _cts.Dispose();
    }
}
