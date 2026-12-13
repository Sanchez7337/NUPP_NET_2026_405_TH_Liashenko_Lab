using System.Collections.Concurrent;

namespace Library.Common.Sync;

public static class SyncPrimitives
{
    public static void RunAll()
    {
        LockDemo();
        MonitorDemo();
        InterlockedDemo();
        SemaphoreDemo();
        SemaphoreSlimDemoAsync().GetAwaiter().GetResult();
        AutoResetEventDemo();
        ManualResetEventDemo();
        MutexDemo();
        ReaderWriterLockDemo();
        BarrierDemo();
        CountdownEventDemo();
        ProducerConsumerDemo();
    }

    public static void LockDemo(int workers = 8, int perWorker = 50_000)
    {
        Header("lock — єдина критична секція для спільного стану");

        var balance = 0;
        var gate = new object();

        Parallel.ForEach(
            Enumerable.Range(1, workers),
            new ParallelOptions { MaxDegreeOfParallelism = workers },
            _ =>
            {
                for (var i = 0; i < perWorker; i++)
                {
                    lock (gate)
                    {
                        balance++;
                    }
                }
            });

        Console.WriteLine($"Загальний результат: очікувалось {workers * perWorker:N0}, отримано {balance:N0}.");
    }

    public static void MonitorDemo()
    {
        Header("Monitor — те саме lock, але з таймаутом та явним Enter/Exit");

        var resource = new object();
        var inside = false;

        var blocked = Task.Run(() =>
        {
            var taken = Monitor.TryEnter(resource, TimeSpan.FromMilliseconds(200));

            try
            {
                return taken && inside;
            }
            finally
            {
                if (taken)
                {
                    Monitor.Exit(resource);
                }
            }
        });

        lock (resource)
        {
            inside = true;
            Thread.Sleep(500);
        }

        Console.WriteLine($"Чи зміг другий потік зайти в секцію за 200 мс: {blocked.Result} (вона була зайнята).");
    }

    public static void InterlockedDemo()
    {
        Header("Interlocked — атомарні операції без блокування потоку");

        var counter = 0;

        Parallel.For(0, 200_000, _ => Interlocked.Increment(ref counter));

        Console.WriteLine($"200 000 атомарних інкрементів => {counter}.");
    }

    public static void SemaphoreDemo(int tasks = 12, int slots = 3)
    {
        Header($"Semaphore — одночасно не більше {slots} учасників");

        using var semaphore = new Semaphore(slots, slots);
        var active = 0;
        var peak = 0;

        var all = Enumerable.Range(1, tasks).Select(index => Task.Run(() =>
        {
            semaphore.WaitOne();

            try
            {
                var now = Interlocked.Increment(ref active);
                InterlockedMax(ref peak, now);
                Thread.Sleep(60);
                Interlocked.Decrement(ref active);
            }
            finally
            {
                semaphore.Release();
            }
        })).ToArray();

        Task.WaitAll(all);

        Console.WriteLine($"Запустили {tasks} задач, пік одночасної роботи — {peak} при {slots} слотах.");
    }

    public static async Task SemaphoreSlimDemoAsync()
    {
        Header("SemaphoreSlim — асинхронне обмеження паралельності без блокування потоків");

        using var throttler = new SemaphoreSlim(2);
        var running = 0;
        var peak = 0;

        var jobs = Enumerable.Range(1, 6).Select(async index =>
        {
            await throttler.WaitAsync();

            try
            {
                var now = Interlocked.Increment(ref running);
                InterlockedMax(ref peak, now);
                await Task.Delay(80);
                Interlocked.Decrement(ref running);
            }
            finally
            {
                throttler.Release();
            }
        });

        await Task.WhenAll(jobs);

        Console.WriteLine($"6 асинхронних задач, пік одночасності — {peak}; потік під час очікування не блокувався.");
    }

    public static void AutoResetEventDemo()
    {
        Header("AutoResetEvent — один сигнал відпускає рівно одного чекача");

        using var signal = new AutoResetEvent(false);
        var passed = 0;

        var waiters = Enumerable.Range(1, 3).Select(_ => Task.Run(() =>
        {
            if (signal.WaitOne(2000))
            {
                Interlocked.Increment(ref passed);
            }
        })).ToArray();

        Thread.Sleep(200);
        signal.Set();
        Thread.Sleep(200);

        Console.WriteLine($"Після одного Set() пройшли: {passed}.");

        signal.Set();
        signal.Set();
        Task.WaitAll(waiters);

        Console.WriteLine($"Після ще двох сигналів пройшли: {passed}.");
    }

    public static void ManualResetEventDemo()
    {
        Header("ManualResetEventSlim — відкриті ворота відпускають усіх чекачів");

        using var gate = new ManualResetEventSlim(false);
        var ready = 0;

        var workers = Enumerable.Range(1, 5).Select(_ => Task.Run(() =>
        {
            if (gate.Wait(2000))
            {
                Interlocked.Increment(ref ready);
            }
        })).ToArray();

        Thread.Sleep(200);
        gate.Set();
        Task.WaitAll(workers);

        Console.WriteLine($"Гейт відкрито, чекачів відпущено: {ready}. Стан гейта: {gate.IsSet}.");
    }

    public static void MutexDemo()
    {
        Header("Mutex — взаємне виключення, що працює навіть між процесами");

        using var mutex = new Mutex(false, "LibraryLab2DemoMutex");
        var ownerHolds = false;
        var secondThreadGotIt = false;

        var owner = Task.Run(() =>
        {
            ownerHolds = mutex.WaitOne(1000);

            try
            {
                Thread.Sleep(400);
            }
            finally
            {
                if (ownerHolds)
                {
                    mutex.ReleaseMutex();
                }
            }
        });

        Thread.Sleep(100);

        secondThreadGotIt = mutex.WaitOne(200);

        if (secondThreadGotIt)
        {
            mutex.ReleaseMutex();
        }

        owner.Wait();

        Console.WriteLine($"Власник тримає м'ютекс: {ownerHolds}, іншому потоку місце не дісталось: {!secondThreadGotIt}.");
    }

    public static void ReaderWriterLockDemo()
    {
        Header("ReaderWriterLockSlim — багато читачів паралельно, письменник наодинці");

        using var rwLock = new ReaderWriterLockSlim();
        var shared = new List<int>();
        var concurrentReaders = 0;
        var peakReaders = 0;
        var writes = 0;

        var readers = Enumerable.Range(1, 6).Select(_ => Task.Run(() =>
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                rwLock.EnterReadLock();

                try
                {
                    InterlockedMax(ref peakReaders, Interlocked.Increment(ref concurrentReaders));
                    Thread.Sleep(20);
                    _ = shared.Count;
                    Interlocked.Decrement(ref concurrentReaders);
                }
                finally
                {
                    rwLock.ExitReadLock();
                }
            }
        })).ToArray();

        var writers = Enumerable.Range(1, 2).Select(_ => Task.Run(() =>
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                rwLock.EnterWriteLock();

                try
                {
                    shared.Add(attempt);
                    Interlocked.Increment(ref writes);
                }
                finally
                {
                    rwLock.ExitWriteLock();
                }
            }
        })).ToArray();

        Task.WaitAll([.. readers, .. writers]);

        Console.WriteLine($"Пік одночасних читачів: {peakReaders}, записів: {writes}, елементів у списку: {shared.Count}.");
    }

    public static void BarrierDemo(int workers = 4, int phases = 3)
    {
        Header("Barrier — потоки синхронізуються на спільних фазах");

        using var barrier = new Barrier(workers, participant =>
        {
            Console.WriteLine($"  фаза {participant.CurrentPhaseNumber} завершена всіма {workers} потоками");
        });

        var all = Enumerable.Range(1, workers).Select(index => Task.Run(() =>
        {
            for (var phase = 0; phase < phases; phase++)
            {
                Thread.Sleep(20 * (index + phase));
                barrier.SignalAndWait();
            }
        })).ToArray();

        Task.WaitAll(all);

        Console.WriteLine($"Усі потоки пройшли {phases} фаз, поточна фаза: {barrier.CurrentPhaseNumber}.");
    }

    public static void CountdownEventDemo(int workers = 5)
    {
        Header("CountdownEvent — чекаємо, доки N задач не повідомлять про завершення");

        using var countdown = new CountdownEvent(workers);

        for (var index = 0; index < workers; index++)
        {
            Task.Run(() =>
            {
                Thread.Sleep(40);
                countdown.Signal();
            });
        }

        countdown.Wait(TimeSpan.FromSeconds(5));

        Console.WriteLine($"Лишилось задач у лічильнику: {countdown.CurrentCount}, дозвіл отримано: {countdown.IsSet}.");
    }

    public static void ProducerConsumerDemo(int items = 200)
    {
        Header("BlockingCollection над ConcurrentQueue — виробник/споживач з обмеженою чергою");

        using var queue = new BlockingCollection<int>(new ConcurrentQueue<int>(), 32);

        var produced = Task.Run(() =>
        {
            for (var i = 0; i < items; i++)
            {
                queue.Add(i);
            }

            queue.CompleteAdding();
        });

        var consumed = 0;

        var consumers = Enumerable.Range(1, 3).Select(_ => Task.Run(() =>
        {
            foreach (var _ in queue.GetConsumingEnumerable())
            {
                Interlocked.Increment(ref consumed);
            }
        })).ToArray();

        produced.Wait();
        Task.WaitAll(consumers);

        Console.WriteLine($"Виробник дав {items} елементів, споживачі забрали {consumed}.");
    }

    private static void InterlockedMax(ref int target, int candidate)
    {
        var current = Volatile.Read(ref target);

        while (candidate > current)
        {
            var previous = Interlocked.CompareExchange(ref target, candidate, current);

            if (previous == current)
            {
                break;
            }

            current = previous;
        }
    }

    private static void Header(string title)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"\n--- {title} ---");
        Console.ResetColor();
    }
}
