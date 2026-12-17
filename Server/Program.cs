using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Shared;

namespace Server
{
    class ServerProgram
    {
        private static int clientCounter = 0;
        private static int timeServerDelayMs = 0;

        private static readonly object slotLock = new object();
        private static readonly SemaphoreSlim slotSemaphore = new SemaphoreSlim(1, 1);

    //
        private static readonly string LogFilePath =
            Path.Combine(AppContext.BaseDirectory, "server.log");

        static void Log(string message)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
            Console.WriteLine(line);
            try { File.AppendAllText(LogFilePath, line + Environment.NewLine); } catch { }
        }

        static async Task Main()
        {
            // Очищаем журнал при старте
            try { File.WriteAllText(LogFilePath, ""); } catch { }

            Log("==================================================================");
            Log("  СЕРВЕР МЕДИЦИНСКОГО ЦЕНТРА (ЛР №5)");
            Log("  Архитектура: Client → Server → Primary ─replication→ Replica");
            Log($"  Запущен (UTC): {DateTime.UtcNow:HH:mm:ss.fff}");
            Log($"  Порт: 8888");
            Log($"  Журнал: {LogFilePath}");
            Log("==================================================================");

            try
            {
                Database.Initialize();
                Log("Primary и Replica инициализированы.");
                Log($"Primary: {Database.Primary.DbPath}");
                Log($"Replica: {Database.Replica.DbPath}");
                Log($"Начальное состояние: {Database.Primary.Name} = {Database.Replica.Name}");
            }
            catch (Exception ex)
            {
                Log($"ОШИБКА БД: {ex.Message}");
                return;
            }

            Log("Ожидание подключений...\n");
            int port = int.Parse(Environment.GetEnvironmentVariable("SERVER_PORT") ?? "8888");
            string dbPath = Environment.GetEnvironmentVariable("DB_PATH") ?? "primary.db";

            TcpListener server = new TcpListener(IPAddress.Any, port);
            server.Start();

            while (true)
            {
                TcpClient client = await server.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleClient(client));
            }
        }

        static async Task HandleClient(TcpClient client)
        {
            int clientId = Interlocked.Increment(ref clientCounter);
            Log($"Client {clientId} -- START");

            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] buffer = new byte[4096];
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    string requestJson = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    Request? request = JsonConvert.DeserializeObject<Request>(requestJson);
                    if (request == null) return;

                    Log($"Client {clientId} -- операция: {request.Operation}");

                    Response response = await ProcessRequestAsync(request, clientId);

                    string responseJson = JsonConvert.SerializeObject(response);
                    byte[] responseBytes = Encoding.UTF8.GetBytes(responseJson);
                    await stream.WriteAsync(responseBytes, 0, responseBytes.Length);

                    Log($"Client {clientId} -- ответ: {response.Message}");
                }
            }
            catch (Exception ex)
            {
                Log($"Client {clientId} -- ОШИБКА: {ex.Message}");
            }
            finally
            {
                Log($"Client {clientId} -- END\n");
            }
        }

        static async Task<Response> ProcessRequestAsync(Request request, int clientId)
        {
            try
            {
                switch (request.Operation)
                {
                    case "GetPatients":      return GetPatients(clientId);
                    case "GetDoctors":       return GetDoctors(clientId);
                    case "GetServices":      return GetServices(request, clientId);
                    case "RegisterPatient":  return RegisterPatient(request, clientId);
                    case "GetAppointmentsCount": return GetAppointmentsCount(clientId);

                    case "BookWithLock":          return BookWithLock(clientId, request);
                    case "BookWithSemaphore":     return await BookWithSemaphoreAsync(clientId, request);
                    case "BookWithRaceCondition": return await BookWithRaceConditionAsync(clientId, request);

                    case "BookAppointmentTransaction":        return await BookAppointmentTransactionAsync(request, clientId, useError: false);
                    case "BookAppointmentTransactionError":   return await BookAppointmentTransactionAsync(request, clientId, useError: true);
                    case "BookAppointmentNoTransaction":      return await BookAppointmentNoTransactionAsync(request, clientId, useError: false);
                    case "BookAppointmentNoTransactionError": return await BookAppointmentNoTransactionAsync(request, clientId, useError: true);

                    case "GetSlotStatus": return GetSlotStatus(request, clientId);
                    case "ResetSlots":    return ResetSlots(request, clientId);
                    case "TIME_REQUEST":  return await HandleTimeRequestAsync(request, clientId);
                    case "SetTimeServerDelay": return SetTimeServerDelay(request, clientId);

//
                    case "GetSlotStatusBoth":       return GetSlotStatusBoth(request, clientId);
                    case "GetReplicationStatus":    return GetReplicationStatus(clientId);
                    case "FailPrimary":             return SetPrimaryState(DbState.UNAVAILABLE, clientId);
                    case "RecoverPrimary":          return RecoverPrimary(clientId);
                    case "FailReplica":             return SetReplicaState(DbState.UNAVAILABLE, clientId);
                    case "RecoverReplica":          return SetReplicaState(DbState.AVAILABLE, clientId);
                    case "SyncReplicaFromPrimary":  return ForceSyncReplica(clientId);
                    case "SyncPrimaryFromReplica":  return ForceSyncPrimary(clientId);
                    // ЛР7
                    case "ClusterReset":        return ClusterReset(clientId);
                    case "ClusterStatus":       return ClusterStatus(clientId);
                    case "ElectLeader":         return ElectLeaderOp(clientId);
                    case "FailNode":            return FailNodeOp(request, clientId);
                    case "RecoverNode":         return RecoverNodeOp(request, clientId);
                    case "Heartbeat":           return HeartbeatOp(clientId);
                    case "ProposeValue":        return ProposeValueOp(request, clientId);
                    case "SetVote":       return SetVoteOp(request, clientId);



                    default:
                        return new Response { Success = false, Message = $"Неизвестная операция: {request.Operation}" };
                }
            }
            catch (SqliteException ex)
            {
                Log($"[ERROR] SqliteException: {ex.Message}");
                return new Response { Success = false, Message = $"Ошибка БД: {ex.Message}" };
            }
            catch (Exception ex)
            {
                Log($"[ERROR] Exception: {ex.Message}");
                return new Response { Success = false, Message = $"Ошибка сервера: {ex.Message}" };
            }
        }

        //  ВЫБОР ЭКЗЕМПЛЯРА (Failover)
        static (DatabaseInstance inst, bool failover) ResolveInstance(int clientId) // выбор базы данных
        {
            Log($"Client {clientId} -- Primary → CHECK");
            if (Database.Primary.IsAvailable)
            {
                Log($"Client {clientId} -- Primary → AVAILABLE");
                return (Database.Primary, false);
            }
            Log($"Client {clientId} -- Primary → UNAVAILABLE");
            Log($"Client {clientId} -- Failover → START");

            if (!Database.Replica.IsAvailable)
            {
                Log($"Client {clientId} -- Replica → UNAVAILABLE");
                throw new InvalidOperationException("Оба экземпляра БД недоступны. Failover невозможен.");
            }
            Log($"Client {clientId} -- Replica → AVAILABLE");
            Log($"Client {clientId} -- Request redirected to Replica");
            return (Database.Replica, true);
        }

        //  ЧТЕНИЕ (с failover)
        static Response GetPatients(int clientId) 
        {
            var (inst, fo) = ResolveInstance(clientId);
            var patients = Database.GetPatients(inst);
            Log($"{inst.Name} -- SELECT Patients: {patients.Count} строк");
            return new Response
            {
                Success = true,
                Message = $"PatientsList ({(fo ? "Replica" : "Primary")})",
                Data = patients
            };
        }

        static Response GetDoctors(int clientId)
        {
            var (inst, fo) = ResolveInstance(clientId);
            var doctors = Database.GetDoctors(inst);
            Log($"{inst.Name} -- SELECT Doctors: {doctors.Count} строк");
            return new Response
            {
                Success = true,
                Message = $"DoctorsList ({(fo ? "Replica" : "Primary")})",
                Data = doctors
            };
        }

        static Response GetServices(Request request, int clientId)
        {
            string? spec = null;
            if (request.Data != null)
            {
                try
                {
                    dynamic? data = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                    if (data != null && data.DoctorId != null)
                    {
                        int docId = (int)data.DoctorId;
                        var doctors = Database.GetDoctors(Database.Primary.IsAvailable ? Database.Primary : Database.Replica);
                        spec = doctors.FirstOrDefault(d => d.Id == docId)?.Specialization;
                    }
                }
                catch { }
            }
            var (inst, _) = ResolveInstance(clientId);
            var services = Database.GetServices(inst, spec);
            Log($"{inst.Name} -- SELECT Services: {services.Count} строк (фильтр: {spec ?? "все"})");
            return new Response { Success = true, Message = "ServicesList", Data = services };
        }

        static Response GetAppointmentsCount(int clientId)
        {
            var (inst, _) = ResolveInstance(clientId);
            int count = Database.GetAppointmentsCountFrom(inst);
            Log($"{inst.Name} -- COUNT Appointments = {count}");
            return new Response
            {
                Success = true,
                Message = "AppointmentsCount",
                Data = new { Count = count, Instance = inst.Name }
            };
        }

        //  Регистрация пациента с репликацией
        static Response RegisterPatient(Request request, int clientId)
        {
            if (request.Data == null)
                return new Response { Success = false, Message = "Данные пациента отсутствуют" };

            Patient? p = JsonConvert.DeserializeObject<Patient>(request.Data.ToString());
            if (p == null)
                return new Response { Success = false, Message = "Некорректные данные" };
            if (string.IsNullOrWhiteSpace(p.FullName))
                return new Response { Success = false, Message = "Имя обязательно" };
            if (string.IsNullOrWhiteSpace(p.Phone))
                return new Response { Success = false, Message = "Телефон обязателен" };

            var (inst, fo) = ResolveInstance(clientId);
            p = Database.RegisterPatientOn(inst, p);
            Log($"{inst.Name} -- INSERT Patient Id={p.Id}, ФИО='{p.FullName}'");

            if (!fo && Database.Replica.IsAvailable)
            {
                try
                {
                    var replicaCopy = Database.RegisterPatientOn(Database.Replica, new Patient
                    {
                        FullName = p.FullName, Phone = p.Phone, Email = p.Email, BirthDate = p.BirthDate
                    });
                    Log($"[REPLICATION] Patient Id={p.Id} Primary → Replica (ReplicaId={replicaCopy.Id})");
                }
                catch (Exception ex)
                {
                    Log($"[REPLICATION] ERROR Patient: {ex.Message}");
                }
            }

            return new Response { Success = true, Message = "PatientRegistered", Data = p };
        }

        //  BookWithLock (с репликацией и failover)
        static Response BookWithLock(int clientId, Request request)
        {
            int doctorId = ReadDoctorId(request);
            lock (slotLock)
            {
                try
                {
                    Log($"Client {clientId} -- BookWithLock START (DoctorId={doctorId})");
                    var (inst, fo) = ResolveInstance(clientId);

                    int before = Database.GetAvailableSlotsFrom(inst, doctorId);
                    Log($"{inst.Name} -- Available = {before}");
                    Thread.Sleep(1000);

                    if (before <= 0)
                    {
                        Log($"{inst.Name} -- FAIL: нет слотов");
                        return new Response
                        {
                            Success = false,
                            Message = $"Нет свободных слотов ({(fo ? "Replica" : "Primary")})",
                            Data = new { RemainingSlots = 0, Instance = inst.Name, Failover = fo }
                        };
                    }

                    bool ok = Database.TryReserveSlotOn(inst, doctorId);
                    int after = Database.GetAvailableSlotsFrom(inst, doctorId);
                    Log($"{inst.Name} -- SUCCESS, Available = {after}");
//////////////////////////////////////
                    if (!fo && Database.Replica.IsAvailable)
                        Database.ReplicateSlotChange(doctorId, after, m => Log(m));

                    return new Response
                    {
                        Success = ok,
                        Message = ok ? "SlotBooked" : "Ошибка обновления",
                        Data = new { RemainingSlots = after, Instance = inst.Name, Failover = fo }
                    };
                }
                catch (Exception ex)
                {
                    Log($"Client {clientId} -- BookWithLock ERROR: {ex.Message}");
                    return new Response { Success = false, Message = ex.Message };
                }
            }
        }

        //  SemaphoreSlim
        static async Task<Response> BookWithSemaphoreAsync(int clientId, Request request)
        {
            int doctorId = ReadDoctorId(request);
            Log($"Client {clientId} -- BookWithSemaphore START (DoctorId={doctorId})");
            await slotSemaphore.WaitAsync();
            try
            {
                var (inst, fo) = ResolveInstance(clientId);
                int before = Database.GetAvailableSlotsFrom(inst, doctorId);
                Log($"{inst.Name} -- Available = {before}");
                await Task.Delay(1000);

                if (before <= 0)
                {
                    Log($"{inst.Name} -- FAIL: нет слотов");
                    return new Response
                    {
                        Success = false,
                        Message = $"Нет свободных слотов ({(fo ? "Replica" : "Primary")})",
                        Data = new { RemainingSlots = 0, Instance = inst.Name, Failover = fo }
                    };
                }

                bool ok = Database.TryReserveSlotOn(inst, doctorId);
                int after = Database.GetAvailableSlotsFrom(inst, doctorId);
                Log($"{inst.Name} -- SUCCESS, Available = {after}");

                if (!fo && Database.Replica.IsAvailable)
                    Database.ReplicateSlotChange(doctorId, after, m => Log(m));

                return new Response
                {
                    Success = ok,
                    Message = ok ? "SlotBooked" : "Ошибка обновления",
                    Data = new { RemainingSlots = after, Instance = inst.Name, Failover = fo }
                };
            }
            finally
            {
                slotSemaphore.Release();
            }
        }

        //  Race condition (без синхронизации)
        static async Task<Response> BookWithRaceConditionAsync(int clientId, Request request)
        {
            int doctorId = ReadDoctorId(request);
            Log($"Client {clientId} -- BookWithRaceCondition START (no lock)");

            var (inst, fo) = ResolveInstance(clientId);
            int before = Database.GetAvailableSlotsFrom(inst, doctorId);
            Log($"{inst.Name} -- Available = {before}");
            await Task.Delay(500);

            if (before <= 0)
            {
                Log($"{inst.Name} -- RESULT: FAIL (нет слотов)");
                return new Response
                {
                    Success = false,
                    Message = "Нет слотов",
                    Data = new { RemainingSlots = before, Instance = inst.Name, Failover = fo }
                };
            }

            bool ok = Database.TryReserveSlotOn(inst, doctorId);
            int after = Database.GetAvailableSlotsFrom(inst, doctorId);
            Log($"{inst.Name} -- RESULT: {ok}, Available = {after}");

            if (!fo && Database.Replica.IsAvailable)
                Database.ReplicateSlotChange(doctorId, after, m => Log(m));

            return new Response
            {
                Success = ok,
                Message = ok ? "SlotBooked(Race)" : "Fail",
                Data = new { RemainingSlots = after, Instance = inst.Name, Failover = fo }
            };
        }

        //  Транзакция
        static async Task<Response> BookAppointmentTransactionAsync(Request request, int clientId, bool useError)
        {
            var (doctorId, patientId, serviceId) = ReadAppointmentParams(request);
            DateTime date = DateTime.UtcNow.AddDays(1);
            Log($"Client {clientId} -- BookAppointmentTransaction (useError={useError})");

            int appointmentsBefore = Database.GetAppointmentsCountFrom(Database.Primary);
            int slotsBefore = Database.GetAvailableSlotsFrom(Database.Primary, doctorId);
            Log($"  [TX] BEFORE: Appointments={appointmentsBefore}, Slots={slotsBefore}");

            using var conn = new SqliteConnection(Database.Primary.ConnectionString);
            conn.Open();
            using var tx = conn.BeginTransaction();
            try
            {
                int newId = InsertAppointmentWithTx(conn, tx, patientId, doctorId, serviceId, date);
                Log($"  [TX] INSERT Appointment Id={newId}");

                if (useError) { await Task.CompletedTask; throw new InvalidOperationException("Смоделированная ошибка в транзакции"); }

                int rows = DecrementSlotWithTx(conn, tx, doctorId);
                if (rows == 0) throw new InvalidOperationException("Нет доступных слотов");
                Log($"  [TX] UPDATE DoctorSlots OK");

                tx.Commit();
                Log($"  [TX] COMMIT выполнен");

                int after = Database.GetAvailableSlotsFrom(Database.Primary, doctorId);
                if (Database.Replica.IsAvailable)
                    Database.ReplicateSlotChange(doctorId, after, m => Log(m));

                return new Response
                {
                    Success = true,
                    Message = "TransactionCommitted",
                    Data = new
                    {
                        AppointmentId = newId,
                        SlotsBefore = slotsBefore,
                        SlotsAfter = after,
                        AppointmentsBefore = appointmentsBefore,
                        AppointmentsAfter = Database.GetAppointmentsCountFrom(Database.Primary),
                        Rollback = false
                    }
                };
            }
            catch (Exception ex)
            {
                tx.Rollback();
                Log($"  [TX] ROLLBACK: {ex.Message}");
                return new Response
                {
                    Success = false,
                    Message = $"Rollback: {ex.Message}",
                    Data = new
                    {
                        SlotsBefore = slotsBefore,
                        SlotsAfter = Database.GetAvailableSlotsFrom(Database.Primary, doctorId),
                        AppointmentsBefore = appointmentsBefore,
                        AppointmentsAfter = Database.GetAppointmentsCountFrom(Database.Primary),
                        Rollback = true
                    }
                };
            }
        }

        static async Task<Response> BookAppointmentNoTransactionAsync(Request request, int clientId, bool useError)
        {
            var (doctorId, patientId, serviceId) = ReadAppointmentParams(request);
            DateTime date = DateTime.UtcNow.AddDays(1);
            Log($"Client {clientId} -- BookAppointmentNoTransaction (useError={useError})");

            int apptBefore = Database.GetAppointmentsCountFrom(Database.Primary);
            int slotsBefore = Database.GetAvailableSlotsFrom(Database.Primary, doctorId);
            Log($"  [NO-TX] BEFORE: Appointments={apptBefore}, Slots={slotsBefore}");

            try
            {
                int newId = Database.InsertAppointmentOn(Database.Primary, patientId, doctorId, serviceId, date);
                Log($"  [NO-TX] INSERT Appointment Id={newId} (уже в БД)");

                if (useError) { await Task.CompletedTask; throw new InvalidOperationException("Смоделированная ошибка без транзакции"); }

                bool ok = Database.TryReserveSlotOn(Database.Primary, doctorId);
                if (!ok) throw new InvalidOperationException("Нет доступных слотов");
                Log($"  [NO-TX] UPDATE DoctorSlots OK");

                int after = Database.GetAvailableSlotsFrom(Database.Primary, doctorId);
                if (Database.Replica.IsAvailable)
                    Database.ReplicateSlotChange(doctorId, after, m => Log(m));

                return new Response
                {
                    Success = true,
                    Message = "NoTransactionCompleted",
                    Data = new
                    {
                        AppointmentId = newId,
                        SlotsBefore = slotsBefore,
                        SlotsAfter = after,
                        AppointmentsBefore = apptBefore,
                        AppointmentsAfter = Database.GetAppointmentsCountFrom(Database.Primary),
                        PartialChange = false
                    }
                };
            }
            catch (Exception ex)
            {
                Log($"  [NO-TX] ERROR: {ex.Message} — отката нет");
                int apptAfter = Database.GetAppointmentsCountFrom(Database.Primary);
                return new Response
                {
                    Success = false,
                    Message = $"NoTransactionError: {ex.Message}",
                    Data = new
                    {
                        SlotsBefore = slotsBefore,
                        SlotsAfter = Database.GetAvailableSlotsFrom(Database.Primary, doctorId),
                        AppointmentsBefore = apptBefore,
                        AppointmentsAfter = apptAfter,
                        PartialChange = apptAfter > apptBefore
                    }
                };
            }
        }

        //  Служебное
        static Response GetSlotStatus(Request request, int clientId)
        {
            int doctorId = ReadDoctorId(request);
            var (inst, _) = ResolveInstance(clientId);
            int slots = Database.GetAvailableSlotsFrom(inst, doctorId);
            Log($"{inst.Name} -- SELECT AvailableSlots (DoctorId={doctorId}) = {slots}");
            return new Response
            {
                Success = true,
                Message = "SlotStatus",
                Data = new { DoctorId = doctorId, AvailableSlots = slots, Instance = inst.Name }
            };
        }

        static Response ResetSlots(Request request, int clientId)
        {
            int doctorId = ReadDoctorId(request);
            Database.ResetSlotsBoth(doctorId, 1);
            Log($"Client {clientId} -- RESET DoctorId={doctorId} → 1 в Primary и Replica");
            return new Response
            {
                Success = true,
                Message = "SlotsResetBoth",
                Data = new { DoctorId = doctorId, AvailableSlots = 1 }
            };
        }

        static async Task<Response> HandleTimeRequestAsync(Request request, int clientId)
        {
            if (timeServerDelayMs > 0) await Task.Delay(timeServerDelayMs);
            DateTime serverTime = DateTime.UtcNow;
            Log($"TIME_REQUEST → {serverTime:HH:mm:ss.fff} (задержка {timeServerDelayMs} мс)");
            return new Response
            {
                Success = true,
                Message = "TIME_RESPONSE",
                Data = new TimeResponse { RequestId = Guid.NewGuid().ToString(), ServerTime = serverTime }
            };
        }

        static Response SetTimeServerDelay(Request request, int clientId)
        {
            int ms = 0;
            try
            {
                dynamic? data = JsonConvert.DeserializeObject<dynamic>(request.Data?.ToString() ?? "{}");
                if (data?.DelayMs != null) ms = (int)data.DelayMs;
            }
            catch { }
            timeServerDelayMs = ms;
            Log($"SetTimeServerDelay = {ms} мс");
            return new Response { Success = true, Message = "TimeDelaySet", Data = new { DelayMs = ms } };
        }

        //  ЛР5 — УПРАВЛЕНИЕ РЕПЛИКАЦИЕЙ И ОТКАЗАМИ //состояние обеих баз
        static Response GetSlotStatusBoth(Request request, int clientId) 
        {
            int doctorId = ReadDoctorId(request);
            int pSlots = Database.Primary.IsAvailable ? Database.GetAvailableSlotsFrom(Database.Primary, doctorId) : -1;
            int rSlots = Database.Replica.IsAvailable ? Database.GetAvailableSlotsFrom(Database.Replica, doctorId) : -1;
            bool consistent = Database.Primary.IsAvailable && Database.Replica.IsAvailable && pSlots == rSlots;

            Log($"GET SlotStatusBoth: Primary[{Database.Primary.State}]={pSlots}, Replica[{Database.Replica.State}]={rSlots}, Consistent={consistent}");

            return new Response
            {
                Success = true,
                Message = "BothSlots",
                Data = new
                {
                    DoctorId = doctorId,
                    PrimaryState = Database.Primary.State.ToString(),
                    ReplicaState = Database.Replica.State.ToString(),
                    PrimarySlots = pSlots,
                    ReplicaSlots = rSlots,
                    Consistent = consistent
                }
            };
        }

        static Response GetReplicationStatus(int clientId) //статус репликации
        {
            int pPat = Database.Primary.IsAvailable ? Database.GetPatients(Database.Primary).Count : -1;//Количество пациентов 
            int rPat = Database.Replica.IsAvailable ? Database.GetPatients(Database.Replica).Count : -1;
            int pApp = Database.Primary.IsAvailable ? Database.GetAppointmentsCountFrom(Database.Primary) : -1;//Количество приёмов 
            int rApp = Database.Replica.IsAvailable ? Database.GetAppointmentsCountFrom(Database.Replica) : -1;

            Log($"GET ReplicationStatus: Primary[{Database.Primary.State}] P={pPat}/A={pApp}, Replica[{Database.Replica.State}] P={rPat}/A={rApp}");

            return new Response
            {
                Success = true,
                Message = "ReplicationStatus",
                Data = new
                {
                    PrimaryState = Database.Primary.State.ToString(),
                    ReplicaState = Database.Replica.State.ToString(),
                    PrimaryPatients = pPat,
                    ReplicaPatients = rPat,
                    PrimaryAppointments = pApp,
                    ReplicaAppointments = rApp
                }
            };
        }

        static Response SetPrimaryState(DbState state, int clientId)
        {
            Log($"==========================================");
            Log($"Client {clientId} -- PRIMARY → {state}");
            Log($"==========================================");
            Database.Primary.State = state;
            return new Response
            {
                Success = true,
                Message = $"Primary{state}",
                Data = new { Primary = state.ToString(), Replica = Database.Replica.State.ToString() }
            };
        }

        static Response SetReplicaState(DbState state, int clientId)
        {
            Log($"==========================================");
            Log($"Client {clientId} -- REPLICA → {state}");
            Log($"==========================================");
            Database.Replica.State = state;
            return new Response
            {
                Success = true,
                Message = $"Replica{state}",
                Data = new { Primary = Database.Primary.State.ToString(), Replica = state.ToString() }
            };
        }
/// ///////////////////////////////////////
        static Response RecoverPrimary(int clientId) //восстановление + синхронизация
        {
            Log($"==========================================");
            Log($"Client {clientId} -- RECOVERY Primary: START");
            Database.Primary.State = DbState.AVAILABLE;
            Log($"Client {clientId} -- Primary → AVAILABLE");

            try
            {
                Database.SyncPrimaryFromReplica();
                Log($"Client {clientId} -- SYNC Replica → Primary: SUCCESS");
                Log($"==========================================");
                return new Response
                {
                    Success = true,
                    Message = "PrimaryRecoveredAndSynced",
                    Data = new
                    {
                        Primary = Database.Primary.State.ToString(),
                        Replica = Database.Replica.State.ToString()
                    }
                };
            }
            catch (Exception ex)
            {
                Log($"Client {clientId} -- SYNC ERROR: {ex.Message}");
                return new Response { Success = false, Message = $"Sync failed: {ex.Message}" };
            }
        }

        static Response ForceSyncReplica(int clientId) //принудительная синхронизация Replica
        {
            try
            {
                Database.SyncReplicaFromPrimary();
                Log($"Client {clientId} -- SYNC Primary → Replica: SUCCESS");
                return new Response { Success = true, Message = "ReplicaSyncedFromPrimary" };
            }
            catch (Exception ex)
            {
                Log($"Client {clientId} -- SYNC ERROR: {ex.Message}");
                return new Response { Success = false, Message = $"Sync failed: {ex.Message}" };
            }
        }

        static Response ForceSyncPrimary(int clientId)
        {
            try
            {
                Database.SyncPrimaryFromReplica();
                Log($"Client {clientId} -- SYNC Replica → Primary: SUCCESS");
                return new Response { Success = true, Message = "PrimarySyncedFromReplica" };
            }
            catch (Exception ex)
            {
                Log($"Client {clientId} -- SYNC ERROR: {ex.Message}");
                return new Response { Success = false, Message = $"Sync failed: {ex.Message}" };
            }
        }

        //  ХЕЛПЕРЫ
        static int ReadDoctorId(Request request)
        {
            int doctorId = 1;
            if (request.Data != null)
            {
                try
                {
                    dynamic? data = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                    if (data?.DoctorId != null) doctorId = (int)data.DoctorId;
                }
                catch { }
            }
            return doctorId;
        }

        static (int doctorId, int patientId, int serviceId) ReadAppointmentParams(Request request)
        {
            int doctorId = 1, patientId = 1, serviceId = 1;
            if (request.Data != null)
            {
                try
                {
                    dynamic? data = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                    if (data?.DoctorId != null) doctorId = (int)data.DoctorId;
                    if (data?.PatientId != null) patientId = (int)data.PatientId;
                    if (data?.ServiceId != null) serviceId = (int)data.ServiceId;
                }
                catch { }
            }
            return (doctorId, patientId, serviceId);
        }

        static int InsertAppointmentWithTx(SqliteConnection conn, SqliteTransaction tx,
                                           int patientId, int doctorId, int serviceId, DateTime date)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO Appointments (PatientId, DoctorId, ServiceId, Date, Status, IsPaid)
                                VALUES (@p,@d,@s,@dt,'Created',0); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("@p", patientId);
            cmd.Parameters.AddWithValue("@d", doctorId);
            cmd.Parameters.AddWithValue("@s", serviceId);
            cmd.Parameters.AddWithValue("@dt", date.ToString("yyyy-MM-dd HH:mm:ss"));
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        static int DecrementSlotWithTx(SqliteConnection conn, SqliteTransaction tx, int doctorId)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"UPDATE DoctorSlots SET AvailableSlots = AvailableSlots - 1
                                WHERE DoctorId=@d AND AvailableSlots > 0";
            cmd.Parameters.AddWithValue("@d", doctorId);
            return cmd.ExecuteNonQuery();
        }

//  ЛР7 — КЛАСТЕР

        static Response ClusterReset(int clientId)
        {
            Log($"[ЛР7] Client {clientId} -- CLUSTER RESET");
            Cluster.ResetAll(m => Log($"[ЛР7] {m}"));
            return new Response { Success = true, Message = "ClusterReset" };
        }

        static Response ClusterStatus(int clientId)
        {
            var list = Cluster.Nodes.Values
                .OrderBy(n => n.Id)
                .Select(n => new
                {
                    n.Id,
                    Status = n.Status.ToString(),
                    Role = n.Role.ToString(),
                    n.VotesYes
                }).ToList();

            Log($"[ЛР7] Client {clientId} -- CLUSTER STATUS");
            foreach (dynamic n in list)
                Log($"[ЛР7]   Node {n.Id}: {n.Status} | Role: {n.Role}");

            return new Response { Success = true, Message = "ClusterStatus", Data = list };
        }

        static Response ElectLeaderOp(int clientId)
        {
            Log($"[ЛР7] Client {clientId} -- ELECT LEADER");
            var leader = Cluster.ElectLeader(m => Log($"[ЛР7] {m}"));
            if (leader == null)
                return new Response { Success = false, Message = "No leader elected" };
            return new Response
            {
                Success = true,
                Message = $"LeaderElected: Node {leader.Id}",
                Data = new { LeaderId = leader.Id }
            };
        }

        static Response FailNodeOp(Request request, int clientId)
        {
            int id = ReadNodeId(request);
            Log($"[ЛР7] Client {clientId} -- FAIL NODE {id}");
            Cluster.FailNode(id, m => Log($"[ЛР7] {m}"));

            var leader = Cluster.GetLeader();
            string msg = leader != null
                ? $"Node{id}Failed; NewLeader=Node{leader.Id}"
                : $"Node{id}Failed; NoLeader";

            return new Response { Success = true, Message = msg };
        }

        static Response RecoverNodeOp(Request request, int clientId)
        {
            int id = ReadNodeId(request);
            Log($"[ЛР7] Client {clientId} -- RECOVER NODE {id}");
            Cluster.RecoverNode(id, m => Log($"[ЛР7] {m}"));
            return new Response { Success = true, Message = $"Node{id}Recovered" };
        }

        static Response HeartbeatOp(int clientId)
        {
            Log($"[ЛР7] Client {clientId} -- HEARTBEAT ROUND");
            Cluster.RunHeartbeat(m => Log($"[ЛР7] {m}"));
            return new Response { Success = true, Message = "HeartbeatDone" };
        }

        static Response ProposeValueOp(Request request, int clientId)
        {
            var leader = Cluster.GetLeader();
            if (leader == null)
                return new Response { Success = false, Message = "No LEADER — сначала вызовите ElectLeader" };

            string value = "ConfigurationVersion=10";
            if (request.Data != null)
            {
                try
                {
                    dynamic? d = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                    if (d?.Value != null) value = (string)d.Value;
                }
                catch { }
            }

            Log($"[ЛР7] Client {clientId} -- PROPOSE from Node {leader.Id}: {value}");
            var result = Cluster.Vote(leader.Id, value, m => Log($"[ЛР7] {m}"));

            return new Response
            {
                Success = result.Achieved,
                Message = result.Achieved ? "CONSENSUS ACHIEVED" : "CONSENSUS NOT ACHIEVED",
                Data = result
            };
        }

        static Response SetVoteOp(Request request, int clientId)
        {
            int id = 1; bool yes = true;
            if (request.Data != null)
            {
                try
                {
                    dynamic? d = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                    if (d?.NodeId != null) id = (int)d.NodeId;
                    if (d?.Yes != null)    yes = (bool)d.Yes;
                }
                catch { }
            }
            Cluster.SetVote(id, yes, m => Log($"[ЛР7] {m}"));
            return new Response { Success = true, Message = $"Node{id}Votes{(yes ? "Yes" : "No")}" };
        }

        // Хелпер для чтения NodeId из запроса
        static int ReadNodeId(Request request)
        {
            if (request.Data == null) return 1;
            try
            {
                dynamic? d = JsonConvert.DeserializeObject<dynamic>(request.Data.ToString());
                return d?.NodeId != null ? (int)d.NodeId : 1;
            }
            catch { return 1; }
                }
            }
        }