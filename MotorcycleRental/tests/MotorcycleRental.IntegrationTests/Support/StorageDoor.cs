using System.Collections.Concurrent;
using System.Net;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using MotorcycleRental.Infrastructure.Storage;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>What the platform asks of the storage.</summary>
public enum StorageCall { List, Upload, Read, Remove, CreateContainer }

/// <summary>How the storage fails for a call.</summary>
public enum StorageFailure
{
    /// <summary>The connection is refused.</summary>
    Refused,

    /// <summary>It answers 503.</summary>
    Unavailable,

    /// <summary>It takes the request and never answers.</summary>
    Silent,

    /// <summary>It does what was asked, and the answer is lost.</summary>
    AnswerLost,

    /// <summary>It sends the first half of the content and nothing else.</summary>
    StopsHalfWay
}

/// <summary>Stands under the client of the storage of one host, so that the storage fails for it alone.</summary>
internal sealed class StorageDoor() : DelegatingHandler(new SocketsHttpHandler())
{
    private readonly ConcurrentDictionary<StorageCall, (StorageFailure Failure, int Times)> _failures = new();
    private readonly ConcurrentQueue<StorageCall> _calls = new();

    /// <summary>Every request that came to the door, each try of the client counted.</summary>
    public IReadOnlyCollection<StorageCall> Calls => _calls;

    /// <summary>How many requests the door made fail.</summary>
    public int Failed { get; private set; }

    public void Fail(StorageCall call, StorageFailure failure, int times = int.MaxValue) => _failures[call] = (failure, times);

    public void Fail(StorageFailure failure)
    {
        foreach (var call in Enum.GetValues<StorageCall>()) Fail(call, failure);
    }

    public void Open() => _failures.Clear();

    /// <summary>What happens before a call goes on.</summary>
    public Func<StorageCall, Task> Before { get; set; } = _ => Task.CompletedTask;

    /// <summary>The options of the product with this door under the client, and a shorter limit for each try when one is given.</summary>
    public BlobClientOptions Options(TimeSpan? eachTry = null)
    {
        var options = BlobStorageService.ClientOptions();
        options.Transport = new HttpClientTransport(this);
        if (eachTry is { } limit) options.Retry.NetworkTimeout = limit;
        return options;
    }

    private static StorageCall CallOf(HttpRequestMessage request)
    {
        var query = request.RequestUri!.Query;
        if (request.Method == HttpMethod.Delete) return StorageCall.Remove;
        if (request.Method == HttpMethod.Put) return query.Contains("restype=container") ? StorageCall.CreateContainer : StorageCall.Upload;
        return query.Contains("comp=list") ? StorageCall.List : StorageCall.Read;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var call = CallOf(request);
        _calls.Enqueue(call);
        await Before(call);
        if (!_failures.TryGetValue(call, out var rule) || rule.Times == 0) return await base.SendAsync(request, cancellationToken);

        _failures[call] = (rule.Failure, rule.Times - 1);
        Failed++;
        switch (rule.Failure)
        {
            case StorageFailure.Unavailable:
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { RequestMessage = request };
            case StorageFailure.Silent:
                await Task.Delay(Timeout.Infinite, cancellationToken);
                break;
            case StorageFailure.AnswerLost:
                (await base.SendAsync(request, cancellationToken)).Dispose();
                break;
            case StorageFailure.StopsHalfWay:
                return await HalfOfAsync(await base.SendAsync(request, cancellationToken), cancellationToken);
        }
        throw new HttpRequestException("The storage is out, on purpose");
    }

    private static async Task<HttpResponseMessage> HalfOfAsync(HttpResponseMessage whole, CancellationToken cancellationToken)
    {
        var content = await whole.Content.ReadAsByteArrayAsync(cancellationToken);
        var half = new StreamContent(new StopsAfter(content[..(content.Length / 2)]));
        foreach (var header in whole.Content.Headers) half.Headers.TryAddWithoutValidation(header.Key, header.Value);
        whole.Content = half;
        return whole;
    }

    /// <summary>Gives its bytes and then waits, as a connection that is open and brings nothing.</summary>
    private sealed class StopsAfter(byte[] bytes) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            if (read == 0) await Task.Delay(Timeout.Infinite, cancellationToken);
            return read;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
