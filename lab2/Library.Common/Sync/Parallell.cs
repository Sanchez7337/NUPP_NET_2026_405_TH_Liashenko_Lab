using Library.Common.Models;
using Library.Common.Services;

namespace Library.Common.Sync;

public static class Parallell
{
    public const int DefaultBatchSize = 1000;

    public static Task<int> CreateManyAsync<T>(
        ICrudServiceAsync<T> service,
        int count = DefaultBatchSize,
        int maxDegree = 0)
        where T : class, IIdentifiable, ICreateNew<T>
        => CreateManyAsync(service, count, () => T.CreateNew(), maxDegree);

    public static async Task<int> CreateManyAsync<T>(
        ICrudServiceAsync<T> service,
        int count,
        Func<T> factory,
        int maxDegree = 0)
        where T : class, IIdentifiable
    {
        ArgumentNullException.ThrowIfNull(service);

        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Кількість елементів не може бути від'ємною.");
        }

        var created = 0;

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegree > 0 ? maxDegree : Environment.ProcessorCount
        };

        await Parallel.ForEachAsync(
            Enumerable.Range(0, count),
            options,
            async (_, _) =>
            {
                if (await service.CreateAsync(factory()))
                {
                    Interlocked.Increment(ref created);
                }
            }).ConfigureAwait(false);

        return created;
    }

    // Кілька сервілів наповнюються одночасно: Task.WhenAll чекає на всі асинхронні задачі
    public static async Task<int[]> CreateManyParallelAsync(params Func<Task<int>>[] jobs)
    {
        var tasks = jobs.Select(job => job()).ToArray();
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    public static (int WithoutLock, int WithLock, int WithInterlocked) RaceDemo(int iterations = 200_000)
    {
        var withoutLock = 0;
        var withLock = 0;
        var withInterlocked = 0L;
        var gate = new object();

        Parallel.For(
            0,
            iterations,
            new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            _ =>
            {
                withoutLock++;
                Interlocked.Increment(ref withInterlocked);

                lock (gate)
                {
                    withLock++;
                }
            });

        return (withoutLock, withLock, (int)withInterlocked);
    }
}
