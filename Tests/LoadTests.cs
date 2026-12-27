using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Shared;
using Xunit;
using Xunit.Abstractions;

namespace Tests
{
    public class LoadTests
    {
        private const string ServerIp = "127.0.0.1";
        private const int ServerPort = 8888;
        private readonly ITestOutputHelper _out;
        public LoadTests(ITestOutputHelper o) => _out = o;

        private Response Send(Request r)
        {
            try
            {
                using var c = new TcpClient(ServerIp, ServerPort);
                using var s = c.GetStream();
                var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(r));
                s.Write(bytes, 0, bytes.Length);
                var buf = new byte[16384];
                int n = s.Read(buf, 0, buf.Length);
                return JsonConvert.DeserializeObject<Response>(Encoding.UTF8.GetString(buf, 0, n))
                       ?? new Response { Success = false, Message = "empty" };
            }
            catch (Exception ex) { return new Response { Success = false, Message = ex.Message }; }
        }
//1 
        [Fact]
        public void L01_Sequential_100Requests()
        {
            const int N = 100;
            var sw = Stopwatch.StartNew();
            int ok = 0, fail = 0;
            for (int i = 0; i < N; i++)
            {
                var r = Send(new Request { Operation = "GetPatients" });
                if (r.Success) ok++; else fail++;
            }
            sw.Stop();
            _out.WriteLine($"[SEQ] {N} запросов: OK={ok}, FAIL={fail}");
            _out.WriteLine($"[SEQ] Время: {sw.ElapsedMilliseconds} мс, RPS = {N * 1000.0 / sw.ElapsedMilliseconds:F1}");
            Assert.Equal(99999999999, ok);
        }

        //  ТЕСТ 2: 50 параллельных клиентов × 10 запросов
        [Fact]
        public async Task L02_Parallel_50Clients_x10()
        {
            const int clients = 50;
            const int perClient = 10;
            var ok = 0;
            var fail = 0;
            var sw = Stopwatch.StartNew();

            var tasks = Enumerable.Range(0, clients).Select(_ => Task.Run(() =>
            {
                for (int i = 0; i < perClient; i++)
                {
                    var r = Send(new Request { Operation = "GetPatients" });
                    if (r.Success) Interlocked.Increment(ref ok);
                    else Interlocked.Increment(ref fail);
                }
            })).ToArray();

            await Task.WhenAll(tasks);
            sw.Stop();
            int total = clients * perClient;
            _out.WriteLine($"[PAR] {clients} клиентов × {perClient} = {total} запросов");
            _out.WriteLine($"[PAR] OK={ok}, FAIL={fail}");
            _out.WriteLine($"[PAR] Время: {sw.ElapsedMilliseconds} мс, RPS = {total * 1000.0 / sw.ElapsedMilliseconds:F1}");
            Assert.Equal(total, ok);
        }

        //  ТЕСТ 3: конкурентное бронирование (lock)
        //  Проверяем, что слоты не уходят в минус
        [Fact]
        public async Task L03_ConcurrentBooking_Lock_NoOverbook()
        {
            // Сброс слотов в 1
            Send(new Request { Operation = "ResetSlots", Data = new { DoctorId = 1 } });

            const int clients = 20;
            var success = 0;
            var failed = 0;
            var tasks = Enumerable.Range(0, clients).Select(_ => Task.Run(() =>
            {
                var r = Send(new Request
                {
                    Operation = "BookWithLock",
                    Data = new { DoctorId = 1 }
                });
                if (r.Success) Interlocked.Increment(ref success);
                else Interlocked.Increment(ref failed);
            })).ToArray();

            await Task.WhenAll(tasks);
            _out.WriteLine($"[LOCK] {clients} клиентов, слотов было 1: SUCCESS={success}, FAIL={failed}");

            // Проверяем, что слот не ушёл в минус
            var status = Send(new Request { Operation = "GetSlotStatus", Data = new { DoctorId = 1 } });
            var o = JObject.FromObject(status.Data!);
            int remaining = o["AvailableSlots"]!.Value<int>();
            _out.WriteLine($"[LOCK] Осталось слотов: {remaining}");

            Assert.Equal(1, success);   // только один должен успеть
            Assert.Equal(0, remaining); // слот не ушёл в минус
        }

        //  ТЕСТ 4: конкурентное бронирование (race condition)
        //  Демонстрируем, что БЕЗ lock слоты уходят в минус
        [Fact]
        public async Task L04_ConcurrentBooking_RaceCondition_MayOverbook()
        {
            Send(new Request { Operation = "ResetSlots", Data = new { DoctorId = 1 } });

            const int clients = 10;
            var success = 0;
            var tasks = Enumerable.Range(0, clients).Select(_ => Task.Run(() =>
            {
                var r = Send(new Request
                {
                    Operation = "BookWithRaceCondition",
                    Data = new { DoctorId = 1 }
                });
                if (r.Success) Interlocked.Increment(ref success);
            })).ToArray();

            await Task.WhenAll(tasks);
            _out.WriteLine($"[RACE] {clients} клиентов, слотов было 1: SUCCESS={success}");
            _out.WriteLine("[RACE] Возможен overbooking — это демонстрация race condition");
            // Не ассертим — цель показать разницу
        }

        //  ТЕСТ 5: смешанная нагрузка (разные операции)
        [Fact]
        public async Task L05_MixedOperations_1000Requests()
        {
            var ops = new[] { "GetPatients", "GetDoctors", "GetServices", "GetAppointmentsCount" };
            const int total = 1000;
            var ok = 0;
            var fail = 0;
            var sw = Stopwatch.StartNew();

            var tasks = Enumerable.Range(0, total).Select(i => Task.Run(() =>
            {
                var op = ops[i % ops.Length];
                var r = Send(new Request { Operation = op });
                if (r.Success) Interlocked.Increment(ref ok);
                else Interlocked.Increment(ref fail);
            })).ToArray();

            await Task.WhenAll(tasks);
            sw.Stop();
            _out.WriteLine($"[MIX] {total} запросов (смешанные): OK={ok}, FAIL={fail}");
            _out.WriteLine($"[MIX] Время: {sw.ElapsedMilliseconds} мс, RPS = {total * 1000.0 / sw.ElapsedMilliseconds:F1}");
            Assert.True(ok >= total * 0.95, $"OK={ok}, ожидалось ≥95%");
        }

        //  ТЕСТ 6: восстановление после недоступности
        [Fact]
        public void L06_Recovery_AfterServerDown()
        {
            var r = Send(new Request { Operation = "GetPatients" });
            _out.WriteLine($"[RECOVERY] Сервер доступен: {r.Success}, ответ: {r.Message}");

        }
    }
}