        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Net.Sockets;
        using System.Text;
        using Newtonsoft.Json;
        using Newtonsoft.Json.Linq;
        using Shared;

        namespace Client
        {
            class ClientProgram
            {
              private static readonly string ServerIp = Environment.GetEnvironmentVariable("SERVER_HOST") ?? "127.0.0.1";
              private static readonly int ServerPort = int.Parse(Environment.GetEnvironmentVariable("SERVER_PORT") ?? "8888");
            
                static void Main()
                {
                    Console.WriteLine("  МЕДИЦИНСКИЙ ЦЕНТР — ЛР №5");
                    Console.WriteLine("  Архитектура: Client → Server → Primary ─replication→ Replica");

                    while (true)
                    {
                        PrintMenu();
                        string? choice = Console.ReadLine();

                        try
                        {
                            switch (choice)
                            {
                                case "1": GetPatients(); break;
                                case "2": RegisterPatient(); break;
                                case "3": GetDoctors(); break;
                                case "4": GetServices(); break;
                                case "5": GetSlotStatus(); break;
                                case "6": ResetSlots(); break;
                                case "14": GetAppointmentsCount(); break;

                                case "7": BookWithLock(); break;
                                case "13": BookWithSemaphore(); break;
                                case "15": BookWithRaceCondition(); break;

                                case "8": RunTransaction(useError: false); break;
                                case "9": RunTransaction(useError: true); break;
                                case "10": RunNoTransaction(useError: false); break;
                                case "11": RunNoTransaction(useError: true); break;

                                case "12": SyncTimeWithServer(); break;

                                case "20": GetSlotStatusBoth(); break;
                                case "21": BookWithLock(); break;                    
                                case "22": FailPrimary(); break;
                                case "23": BookWithLock(); break;                    
                                case "24": RecoverPrimary(); break;
                                case "25": BookWithLock(); break;                    
                                case "26": FailReplica(); break;
                                case "27": RecoverReplica(); break;
                                case "28": GetReplicationStatus(); break;
                                case "29": ForceSyncReplica(); break;
                                case "40": PublishToBothBrokers(); break;
                                case "41": GetEventStats(); break;
                                case "42": GetQueueSize(); break;
                                case "43": ProcessQueue(); break;
                                case "44": PublishWithRetry(); break;
                                case "50": RepublishCreated(); break;
                           
                                case "60": ClusterReset(); break;
                                case "61": ClusterStatus(); break;
                                case "62": ElectLeader(); break;
                                case "63": FailNode(); break;
                                case "64": RecoverNode(); break;
                                case "65": Heartbeat(); break;
                                case "66": ProposeValue(); break;
                                case "67": SetVote(); break;
                                case "70": RunExperiment1(); break;
                                case "71": RunExperiment2(); break;
                                case "72": RunExperiment3(); break;
                                case "73": RunExperiment4(); break;
                                case "74": RunExperiment5_VoteNo(); break;

                                case "0": Console.WriteLine("До свидания!"); return;
                                default: Console.WriteLine("Неверный выбор."); break;
                            }
                        }
                        catch (SocketException)
                        {
                            Console.WriteLine("  Ошибка: Сервер недоступен. Проверьте, запущен ли Server.");
                        }
                        catch (JsonException)
                        {
                            Console.WriteLine("  Ошибка: некорректный ответ сервера (нарушение формата JSON).");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"  Ошибка: {ex.Message}");
                        }
                    }
                }
                
                static void PrintMenu()
                {
                    Console.WriteLine("\n================= МЕНЮ (ЛР5) =================");
                    Console.WriteLine("--- ЛР4: чтение и изменение БД ---");
                    Console.WriteLine("  1.  Список пациентов");
                    Console.WriteLine("  2.  Зарегистрировать пациента");
                    Console.WriteLine("  3.  Список врачей");
                    Console.WriteLine("  4.  Список услуг");
                    Console.WriteLine("  5.  Статус слотов (текущий экземпляр)");
                    Console.WriteLine("  6.  СБРОСИТЬ слоты в 1 (Primary + Replica)");
                    Console.WriteLine(" 14.  Количество приёмов (Appointments)");
                    Console.WriteLine("--- ЛР4: конкурентный доступ ---");
                    Console.WriteLine("  7.  [LOCK]        Забронировать слот");
                    Console.WriteLine(" 13.  [SEMAPHORE]   Забронировать слот");
                    Console.WriteLine(" 15.  [NO LOCK]     Забронировать слот (race condition)");
                    Console.WriteLine("--- ЛР4: транзакции ---");
                    Console.WriteLine("  8.  Транзакция БЕЗ ошибки  (COMMIT)");
                    Console.WriteLine("  9.  Транзакция С ошибкой   (ROLLBACK)");
                    Console.WriteLine(" 10.  БЕЗ транзакции, БЕЗ ошибки");
                    Console.WriteLine(" 11.  БЕЗ транзакции, С ошибкой (частичное изменение)");
                    Console.WriteLine("--- ЛР4: прочее ---");
                    Console.WriteLine(" 12.  Синхронизация времени");
                    Console.WriteLine("--- ЛР5: репликация и отказоустойчивость ---");
                    Console.WriteLine(" 20.  Состояние Primary и Replica (слоты)");
                    Console.WriteLine(" 21.  Бронирование (Primary → Replica)");
                    Console.WriteLine(" 22.  ОТКАЗ Primary");
                    Console.WriteLine(" 23.  Бронирование при отказе Primary (failover)");
                    Console.WriteLine(" 24.  ВОССТАНОВИТЬ Primary + СИНХРОНИЗАЦИЯ");
                    Console.WriteLine(" 25.  Бронирование после восстановления");
                    Console.WriteLine(" 26.  ОТКАЗ Replica");
                    Console.WriteLine(" 27.  ВОССТАНОВИТЬ Replica");
                    Console.WriteLine(" 28.  Статус репликации (счётчики записей)");
                    Console.WriteLine("--- ЛР6: Часть 5 (Broker, очередь, retry, статистика) ---");
                    Console.WriteLine(" 40.  Опубликовать в ОБА Broker");
                    Console.WriteLine(" 41.  Статистика по событиям");
                    Console.WriteLine(" 42.  Размер очередей");
                    Console.WriteLine(" 43.  Обработать очередь");
                    Console.WriteLine(" 44.  Публикация с retry (3 попытки)");
                    Console.WriteLine(" 29.  Синхронизировать Replica ← Primary");
                    Console.WriteLine(" 50.  Опубликовать AppointmentCreated после восстановления");
                    Console.WriteLine("--- ЛР7: выбор лидера и консенсус ---");
                    Console.WriteLine(" 60.  Сбросить кластер (5 узлов)");
                    Console.WriteLine(" 61.  Статус кластера");
                    Console.WriteLine(" 62.  Выбрать лидера");
                    Console.WriteLine(" 63.  Отказать узлу");
                    Console.WriteLine(" 64.  Восстановить узел");
                    Console.WriteLine(" 65.  Heartbeat-опрос");
                    Console.WriteLine(" 66.  Предложить значение и голосовать");
                    Console.WriteLine(" 67.  Настроить голос узла (YES/NO)");
                    Console.WriteLine(" 70.  Эксперимент 1: все 5 доступны");
                    Console.WriteLine(" 71.  Эксперимент 2: отказ 1 узла");
                    Console.WriteLine(" 72.  Эксперимент 3: отказ 2 узлов");
                    Console.WriteLine(" 73.  Эксперимент 4: отказ 3 узлов");
                    Console.WriteLine(" 74.  Эксперимент 5: отрицательное голосование");
                    Console.WriteLine("  0.  Выход");
                    Console.Write("Выберите действие: ");
                }

                static Response SendRequest(Request request)
                {
                    using (TcpClient client = new TcpClient(ServerIp, ServerPort))
                    using (NetworkStream stream = client.GetStream())
                    {
                        string json = JsonConvert.SerializeObject(request);
                        byte[] bytes = Encoding.UTF8.GetBytes(json);
                        stream.Write(bytes, 0, bytes.Length);

                        byte[] buffer = new byte[16384];
                        int read = stream.Read(buffer, 0, buffer.Length);
                        var response = JsonConvert.DeserializeObject<Response>(
                            Encoding.UTF8.GetString(buffer, 0, read));
                        return response ?? new Response { Success = false, Message = "Пустой ответ" };
                    }
                }
        static void RepublishCreated()
        {
            Console.WriteLine("\n[ЛР6] Публикация AppointmentCreated...");
            var resp = SendRequest(new Request
            {
                Operation = "PublishTestEvent",
                Data = new { EventType = "AppointmentCreated", EntityId = 1 }
            });
            Console.WriteLine($"  {resp.Message}");
        }
                
                static void GetPatients()
                {
                    Console.WriteLine("\n[БД] Список пациентов:");
                    var response = SendRequest(new Request { Operation = "GetPatients" });
                    if (response.Success && response.Data != null)
                    {
                        var list = JsonConvert.DeserializeObject<List<Patient>>(response.Data.ToString() ?? "");
                        Console.WriteLine($"  Источник: {response.Message}");
                        Console.WriteLine($"  {"ID",-4} {"ФИО",-30} {"Телефон",-22} {"Email",-25} {"Д.Р."}");
                        Console.WriteLine($"  {new string('-', 95)}");
                        foreach (var p in list)
                            Console.WriteLine($"  {p.Id,-4} {p.FullName,-30} {p.Phone,-22} {p.Email,-25} {p.BirthDate:dd.MM.yyyy}");
                        Console.WriteLine($"  Всего: {list.Count}");
                    }
                    else Console.WriteLine($"  Ошибка: {response.Message}");
                }

                static void GetDoctors()
                {
                    Console.WriteLine("\n[БД] Список врачей:");
                    var response = SendRequest(new Request { Operation = "GetDoctors" });
                    if (response.Success && response.Data != null)
                    {
                        var list = JsonConvert.DeserializeObject<List<Doctor>>(response.Data.ToString() ?? "");
                        Console.WriteLine($"  Источник: {response.Message}");
                        Console.WriteLine($"  {"ID",-4} {"ФИО",-20} {"Специализация",-18} {"Телефон"}");
                        Console.WriteLine($"  {new string('-', 70)}");
                        foreach (var d in list)
                            Console.WriteLine($"  {d.Id,-4} {d.FullName,-20} {d.Specialization,-18} {d.Phone}");
                    }
                    else Console.WriteLine($"  Ошибка: {response.Message}");
                }

                static void GetServices()
                {
                    Console.WriteLine("\n[БД] Список услуг:");
                    var response = SendRequest(new Request { Operation = "GetServices" });
                    if (response.Success && response.Data != null)
                    {
                        var list = JsonConvert.DeserializeObject<List<Service>>(response.Data.ToString() ?? "");
                        Console.WriteLine($"  {"ID",-4} {"Название",-35} {"Цена",-10} {"Специализация"}");
                        Console.WriteLine($"  {new string('-', 80)}");
                        foreach (var s in list)
                            Console.WriteLine($"  {s.Id,-4} {s.Name,-35} {s.Price,-10:F2} {s.Specialization}");
                    }
                    else Console.WriteLine($"  Ошибка: {response.Message}");
                }

                static void RegisterPatient()
                {
                    Console.WriteLine("\n[БД] Регистрация нового пациента:");
                    Console.Write("  ФИО: "); string fullName = Console.ReadLine() ?? "";
                    Console.Write("  Телефон: "); string phone = Console.ReadLine() ?? "";
                    Console.Write("  Email: "); string email = Console.ReadLine() ?? "";
                    Console.Write("  Дата рождения (ДД.ММ.ГГГГ): "); string dateStr = Console.ReadLine() ?? "";

                    if (!DateTime.TryParseExact(dateStr, "dd.MM.yyyy",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out var bd))
                    {
                        Console.WriteLine(" Некорректная дата. Ожидается формат ДД.ММ.ГГГГ.");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone))
                    {
                        Console.WriteLine(" ФИО и телефон обязательны.");
                        return;
                    }

                    var p = new Patient { FullName = fullName, Phone = phone, Email = email, BirthDate = bd };
                    var resp = SendRequest(new Request { Operation = "RegisterPatient", Data = p });

                    if (resp.Success)
                    {
                        var created = JsonConvert.DeserializeObject<Patient>(resp.Data?.ToString() ?? "");
                        Console.WriteLine($" Пациент добавлен. ID = {created?.Id}");
                    }
                    else Console.WriteLine($" {resp.Message}");
                }

                static void GetSlotStatus()
                {
                    Console.Write("\n[СТАТУС] DoctorId (по умолчанию 1): ");
                    string? input = Console.ReadLine();
                    int doctorId = int.TryParse(input, out var v) ? v : 1;

                    var resp = SendRequest(new Request
                    {
                        Operation = "GetSlotStatus",
                        Data = new { DoctorId = doctorId }
                    });

                    if (resp.Success && resp.Data != null)
                    {
                        var obj = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  DoctorId = {obj["DoctorId"]}, AvailableSlots = {obj["AvailableSlots"]}, Экземпляр = {obj["Instance"]}");
                    }
                    else Console.WriteLine($"  Ошибка: {resp.Message}");
                }

                static void ResetSlots()
                {
                    Console.Write("\n[СБРОС] DoctorId (по умолчанию 1): ");
                    string? input = Console.ReadLine();
                    int doctorId = int.TryParse(input, out var v) ? v : 1;

                    var resp = SendRequest(new Request
                    {
                        Operation = "ResetSlots",
                        Data = new { DoctorId = doctorId }
                    });
                    Console.WriteLine($"  {resp.Message}");
                }

                static void GetAppointmentsCount()
                {
                    Console.WriteLine("\n[БД] Количество приёмов:");
                    var resp = SendRequest(new Request { Operation = "GetAppointmentsCount" });
                    if (resp.Success && resp.Data != null)
                    {
                        var obj = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  Appointments = {obj["Count"]}, Экземпляр = {obj["Instance"]}");
                    }
                    else Console.WriteLine($"  Ошибка: {resp.Message}");
                }

                
                //  ЛР4 — КОНКУРЕНТНЫЙ ДОСТУП
                
                static void BookWithLock()
                {
                    Console.WriteLine("\n[LOCK] Бронирование слота (lock).");
                    Console.WriteLine("       Запустите ВТОРОЙ клиент и выберите тот же пункт одновременно.");
                    Console.Write("  DoctorId (по умолчанию 1): ");
                    string? input = Console.ReadLine();
                    int doctorId = int.TryParse(input, out var v) ? v : 1;

                    Console.WriteLine("  → отправка запроса на сервер...");
                    var resp = SendRequest(new Request
                    {
                        Operation = "BookWithLock",
                        Data = new { DoctorId = doctorId }
                    });

                    PrintConcurrentResult(resp, "lock");
                }

                static void BookWithSemaphore()
                {
                    Console.WriteLine("\n[SEMAPHORE] Бронирование слота (SemaphoreSlim).");
                    Console.Write("  DoctorId (по умолчанию 1): ");
                    string? input = Console.ReadLine();
                    int doctorId = int.TryParse(input, out var v) ? v : 1;

                    var resp = SendRequest(new Request
                    {
                        Operation = "BookWithSemaphore",
                        Data = new { DoctorId = doctorId }
                    });

                    PrintConcurrentResult(resp, "SemaphoreSlim");
                }

                static void BookWithRaceCondition()
                {
                    Console.WriteLine("\n[NO LOCK] Бронирование БЕЗ синхронизации (race condition).");
                    Console.Write("  DoctorId (по умолчанию 1): ");
                    string? input = Console.ReadLine();
                    int doctorId = int.TryParse(input, out var v) ? v : 1;

                    var resp = SendRequest(new Request
                    {
                        Operation = "BookWithRaceCondition",
                        Data = new { DoctorId = doctorId }
                    });

                    PrintConcurrentResult(resp, "none");
                }

                static void PrintConcurrentResult(Response resp, string mechanism)
                {
                    Console.WriteLine("\n  -------- РЕЗУЛЬТАТ --------");
                    Console.WriteLine($"  Механизм : {mechanism}");
                    if (resp.Data != null)
                    {
                        var obj = JObject.FromObject(resp.Data);
                        if (obj["RemainingSlots"] != null) Console.WriteLine($"  Осталось : {obj["RemainingSlots"]}");
                        if (obj["Instance"] != null)       Console.WriteLine($"  Экземпляр: {obj["Instance"]}");
                        if (obj["Failover"] != null)       Console.WriteLine($"  Failover : {(obj["Failover"]!.Value<bool>() ? "ДА" : "НЕТ")}");
                    }
                    if (resp.Success) Console.WriteLine("  Статус   : SUCCESS — слот забронирован");
                    else              Console.WriteLine($"  Статус   : FAIL — {resp.Message}");
                }

                
                //  ЛР4 — ТРАНЗАКЦИИ
                
                static void RunTransaction(bool useError)
                {
                    Console.WriteLine(useError
                        ? "\n[TX] С ТРАНЗАКЦИЕЙ, С ошибкой (ожидаем ROLLBACK):"
                        : "\n[TX] С ТРАНЗАКЦИЕЙ, БЕЗ ошибки (ожидаем COMMIT):");

                    var op = useError ? "BookAppointmentTransactionError" : "BookAppointmentTransaction";
                    var resp = SendRequest(new Request
                    {
                        Operation = op,
                        Data = new { PatientId = 1, DoctorId = 1, ServiceId = 1 }
                    });
                    PrintTransactionResult(resp, useError);
                }

                static void RunNoTransaction(bool useError)
                {
                    Console.WriteLine(useError
                        ? "\n[NO-TX] БЕЗ транзакции, С ошибкой (ожидаем ЧАСТИЧНОЕ изменение):"
                        : "\n[NO-TX] БЕЗ транзакции, БЕЗ ошибки:");

                    var op = useError ? "BookAppointmentNoTransactionError" : "BookAppointmentNoTransaction";
                    var resp = SendRequest(new Request
                    {
                        Operation = op,
                        Data = new { PatientId = 1, DoctorId = 1, ServiceId = 1 }
                    });
                    PrintTransactionResult(resp, useError);
                }

                static void PrintTransactionResult(Response resp, bool useError)
                {
                    Console.WriteLine("\n  ----------------- РЕЗУЛЬТАТ -----------------");
                    Console.WriteLine($"  {resp.Message}");

                    if (resp.Data != null)
                    {
                        var obj = JObject.FromObject(resp.Data);
                        Console.WriteLine("\n  --- Состояние БД до и после ---");
                        Console.WriteLine($"  Appointments : было {obj["AppointmentsBefore"]}, стало {obj["AppointmentsAfter"]}");
                        Console.WriteLine($"  AvailableSlots: было {obj["SlotsBefore"]}, стало {obj["SlotsAfter"]}");

                        if (obj["PartialChange"] != null)
                            Console.WriteLine($"\n  Частичное изменение данных: {(obj["PartialChange"]!.Value<bool>() ? "ДА" : "НЕТ")}");
                        if (obj["Rollback"] != null)
                            Console.WriteLine($"  Откат (ROLLBACK): {(obj["Rollback"]!.Value<bool>() ? "ДА" : "НЕТ")}");

                        Console.WriteLine("\n  --- Вывод ---");
                        if (useError)
                        {
                            bool partial = obj["PartialChange"] != null && obj["PartialChange"]!.Value<bool>();
                            bool rolledBack = obj["Rollback"] != null && obj["Rollback"]!.Value<bool>();
                            if (partial && !rolledBack)
                                Console.WriteLine("  БЕЗ транзакции: операция 1 уже в БД, отката нет.");
                            else if (rolledBack)
                                Console.WriteLine("  С транзакцией: изменения отменены, БД в исходном состоянии.");
                        }
                        else
                        {
                            Console.WriteLine("  Операции зафиксированы (COMMIT).");
                        }
                    }
                }

                
                //  ЛР4 — ВРЕМЯ
                
                static void SyncTimeWithServer()
                {
                    Console.WriteLine("\n[ВРЕМЯ] Синхронизация времени с сервером (метод Кристиана):");
                    try
                    {
                        DateTime t0 = DateTime.UtcNow;
                        var resp = SendRequest(new Request { Operation = "TIME_REQUEST" });
                        DateTime t1 = DateTime.UtcNow;

                        if (!resp.Success) { Console.WriteLine($"  {resp.Message}"); return; }

                        var tr = JsonConvert.DeserializeObject<TimeResponse>(resp.Data?.ToString() ?? "");
                        if (tr == null) { Console.WriteLine("  Некорректный ответ"); return; }

                        TimeSpan rtt = t1 - t0;
                        TimeSpan offset = tr.ServerTime - (t0 + rtt / 2);
                        Console.WriteLine($"  RTT          : {rtt.TotalMilliseconds:F1} мс");
                        Console.WriteLine($"  Server time  : {tr.ServerTime:HH:mm:ss.fff}");
                        Console.WriteLine($"  Offset       : {offset.TotalMilliseconds:F1} мс");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"  Ошибка синхронизации: {ex.Message}");
                    }
                }

                
                //  ЛР5 — РЕПЛИКАЦИЯ И ОТКАЗОУСТОЙЧИВОСТЬ
                

                /// <summary>Показать состояние Primary и Replica и сравнить слоты.</summary>
                static void GetSlotStatusBoth()
                {
                    Console.Write("\n[ЛР5] DoctorId (по умолчанию 1): ");
                    int doctorId = int.TryParse(Console.ReadLine(), out var v) ? v : 1;

                    var resp = SendRequest(new Request
                    {
                        Operation = "GetSlotStatusBoth",
                        Data = new { DoctorId = doctorId }
                    });

                    if (!resp.Success || resp.Data == null)
                    {
                        Console.WriteLine($"  Ошибка: {resp.Message}");
                        return;
                    }

                    var o = JObject.FromObject(resp.Data);
                    string ps = o["PrimaryState"]!.ToString();
                    string rs = o["ReplicaState"]!.ToString();
                    string pSlots = o["PrimarySlots"]!.ToString();
                    string rSlots = o["ReplicaSlots"]!.ToString();
                    bool consistent = o["Consistent"]!.Value<bool>();

                    Console.WriteLine("\n  ----------------- СОСТОЯНИЕ ЛР5 -----------------");
                    Console.WriteLine($"  Primary [{ps}]: AvailableSlots = {pSlots}");
                    Console.WriteLine($"  Replica [{rs}]: AvailableSlots = {rSlots}");
                    Console.WriteLine($"  Согласованы: {(consistent ? "ДА" : "НЕТ")}");
                }

                /// <summary>Смоделировать отказ Primary (переключение состояния на сервере).</summary>
                static void FailPrimary()
                {
                    Console.WriteLine("\n[ЛР5] ОТКАЗ PRIMARY...");
                    var resp = SendRequest(new Request { Operation = "FailPrimary" });
                    Console.WriteLine($"  {resp.Message}");
                    if (resp.Data != null)
                    {
                        var o = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  Primary = {o["Primary"]}, Replica = {o["Replica"]}");
                    }
                }

                /// <summary>Восстановить Primary и синхронизировать его из Replica (Recovery).</summary>
                static void RecoverPrimary()
                {
                    Console.WriteLine("\n[ЛР5] ВОССТАНОВЛЕНИЕ PRIMARY + СИНХРОНИЗАЦИЯ...");
                    var resp = SendRequest(new Request { Operation = "RecoverPrimary" });
                    Console.WriteLine($"  {resp.Message}");
                    if (resp.Success && resp.Data != null)
                    {
                        var o = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  Primary = {o["Primary"]}, Replica = {o["Replica"]}");
                        Console.WriteLine("  → теперь выберите пункт 20 для проверки согласованности.");
                    }
                }

                /// <summary>Смоделировать отказ Replica.</summary>
                static void FailReplica()
                {
                    Console.WriteLine("\n[ЛР5] ОТКАЗ REPLICA...");
                    var resp = SendRequest(new Request { Operation = "FailReplica" });
                    Console.WriteLine($"  {resp.Message}");
                    if (resp.Data != null)
                    {
                        var o = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  Primary = {o["Primary"]}, Replica = {o["Replica"]}");
                    }
                }

                /// <summary>Восстановить Replica.</summary>
                static void RecoverReplica()
                {
                    Console.WriteLine("\n[ЛР5] ВОССТАНОВЛЕНИЕ REPLICA...");
                    var resp = SendRequest(new Request { Operation = "RecoverReplica" });
                    Console.WriteLine($"  {resp.Message}");
                    if (resp.Data != null)
                    {
                        var o = JObject.FromObject(resp.Data);
                        Console.WriteLine($"  Primary = {o["Primary"]}, Replica = {o["Replica"]}");
                    }
                }

                /// <summary>Статус репликации: состояния и счётчики записей в каждом экземпляре.</summary>
                static void GetReplicationStatus()
                {
                    Console.WriteLine("\n[ЛР5] Статус репликации:");
                    var resp = SendRequest(new Request { Operation = "GetReplicationStatus" });
                    if (!resp.Success || resp.Data == null)
                    {
                        Console.WriteLine($"  Ошибка: {resp.Message}");
                        return;
                    }
                    var o = JObject.FromObject(resp.Data);
                    Console.WriteLine($"  Primary [{o["PrimaryState"]}]: Patients = {o["PrimaryPatients"]}, Appointments = {o["PrimaryAppointments"]}");
                    Console.WriteLine($"  Replica [{o["ReplicaState"]}]: Patients = {o["ReplicaPatients"]}, Appointments = {o["ReplicaAppointments"]}");
                    bool samePatients = o["PrimaryPatients"]!.Value<int>() == o["ReplicaPatients"]!.Value<int>();
                    bool sameAppts = o["PrimaryAppointments"]!.Value<int>() == o["ReplicaAppointments"]!.Value<int>();
                    Console.WriteLine($"  Пациенты совпадают: {(samePatients ? "ДА" : "НЕТ")}");
                    Console.WriteLine($"  Приёмы совпадают:   {(sameAppts ? "ДА" : "НЕТ")}");
                }

                /// <summary>Принудительно перезалить Replica из Primary.</summary>
                static void ForceSyncReplica()
                {
                    Console.WriteLine("\n[ЛР5] Синхронизация Replica ← Primary...");
                    var resp = SendRequest(new Request { Operation = "SyncReplicaFromPrimary" });
                    Console.WriteLine($"  {resp.Message}");
                }
                
        //  ЛР6 Часть 5: ОПЕРАЦИИ С BROKER

        static void PublishToBothBrokers()
        {
            Console.WriteLine("\n[ЛР6-5] Публикация в ОБА Broker...");
            var resp = SendRequest(new Request
            {
                Operation = "PublishToBothBrokers",
                Data = new { EventType = "AppointmentCreated", EntityId = 1 }
            });
            Console.WriteLine(resp.Success ? $"  {resp.Message}" : $"  {resp.Message}");
        }

        static void GetEventStats()
        {
            Console.WriteLine("\n[ЛР6-5] Статистика по событиям:");
            var resp = SendRequest(new Request { Operation = "GetEventStats" });
            if (!resp.Success || resp.Data == null) { Console.WriteLine($"  Ошибка: {resp.Message}"); return; }

            var o = JObject.FromObject(resp.Data);
            Console.WriteLine("  Broker1[MainBroker]:");
            foreach (var kv in o["Broker1"]!.ToObject<Dictionary<string, int>>()!)
                Console.WriteLine($"    {kv.Key}: {kv.Value}");
            Console.WriteLine("  Broker2[SecondaryBroker]:");
            foreach (var kv in o["Broker2"]!.ToObject<Dictionary<string, int>>()!)
                Console.WriteLine($"    {kv.Key}: {kv.Value}");
        }

        static void GetQueueSize()
        {
            Console.WriteLine("\n[ЛР6-5] Размер очередей:");
            var resp = SendRequest(new Request { Operation = "GetQueueSize" });
            if (!resp.Success || resp.Data == null) { Console.WriteLine($"  Ошибка: {resp.Message}"); return; }

            var o = JObject.FromObject(resp.Data);
            Console.WriteLine($"  Broker1: {o["Broker1Queue"]} событий");
            Console.WriteLine($"  Broker2: {o["Broker2Queue"]} событий");
        }

        static void ProcessQueue()
        {
            Console.WriteLine("\n[ЛР6-5] Обработка очереди...");
            var resp = SendRequest(new Request { Operation = "ProcessQueue" });
            Console.WriteLine(resp.Success ? $"  {resp.Message}" : $"  {resp.Message}");
        }

        static void PublishWithRetry()
        {
            Console.WriteLine("\n[ЛР6-5] Публикация с retry (3 попытки)...");
            var resp = SendRequest(new Request
            {
                Operation = "PublishWithRetry",
                Data = new { EventType = "AppointmentCreated", EntityId = 1 }
            });
            Console.WriteLine(resp.Success ? $"  {resp.Message}" : $"  {resp.Message}");
        }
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

        //  ЛР7 — КЛАСТЕР (клиент)

        static void ClusterReset()
        {
            Console.WriteLine("\n[ЛР7] Сброс кластера...");
            var r = SendRequest(new Request { Operation = "ClusterReset" });
            Console.WriteLine($"  {r.Message}");
        }

        static void ClusterStatus()
        {
            Console.WriteLine("\n[ЛР7] Статус кластера:");
            var r = SendRequest(new Request { Operation = "ClusterStatus" });
            if (!r.Success || r.Data == null) { Console.WriteLine($"  {r.Message}"); return; }

            var list = JsonConvert.DeserializeObject<List<dynamic>>(r.Data.ToString()!);
            Console.WriteLine($"  {"ID",-4} {"STATUS",-10} {"ROLE",-10} {"VOTES"}");
            Console.WriteLine($"  {new string('-', 40)}");
            foreach (var n in list!)
                Console.WriteLine($"  {n.Id,-4} {n.Status,-10} {n.Role,-10} {(n.VotesYes == true ? "YES" : "NO")}");
            Console.WriteLine($"  Majority = 3 (из 5)");
        }

        static void ElectLeader()
        {
            Console.WriteLine("\n[ЛР7] Выбор лидера...");
            var r = SendRequest(new Request { Operation = "ElectLeader" });
            Console.WriteLine($"  {r.Message}");
        }

        static void FailNode()
        {
            Console.Write("  ID узла для отказа (1..5): ");
            int id = int.TryParse(Console.ReadLine(), out var v) ? v : 5;
            var r = SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = id } });
            Console.WriteLine($"  {r.Message}");
        }

        static void RecoverNode()
        {
            Console.Write("  ID узла для восстановления (1..5): ");
            int id = int.TryParse(Console.ReadLine(), out var v) ? v : 5;
            var r = SendRequest(new Request { Operation = "RecoverNode", Data = new { NodeId = id } });
            Console.WriteLine($"  {r.Message}");
        }

        static void Heartbeat()
        {
            Console.WriteLine("\n[ЛР7] Heartbeat-опрос...");
            var r = SendRequest(new Request { Operation = "Heartbeat" });
            Console.WriteLine($"  {r.Message}");
        }

        static void ProposeValue()
        {
            Console.Write("  Значение (Enter = ConfigurationVersion=10): ");
            var val = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(val)) val = "ConfigurationVersion=10";
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = val } });
            Console.WriteLine($"  {r.Message}");
            if (r.Data != null)
            {
                var o = JObject.FromObject(r.Data);
                Console.WriteLine($"  YES = {o["YesCount"]}, NO = {o["NoCount"]}, Majority = {o["Majority"]}, Available = {o["TotalAvailable"]}");
            }
        }

        static void SetVote()
        {
            Console.Write("  ID узла (1..5): ");
            int id = int.TryParse(Console.ReadLine(), out var v) ? v : 1;
            Console.Write("  Голос: 1=YES, 0=NO: ");
            bool yes = (Console.ReadLine() ?? "1") != "0";
            var r = SendRequest(new Request { Operation = "SetVote", Data = new { NodeId = id, Yes = yes } });
            Console.WriteLine($"  {r.Message}");
        }

        // ─────────── ЭКСПЕРИМЕНТЫ ───────────

        static void RunExperiment1()
        {
            
            Console.WriteLine("║ ЭКСПЕРИМЕНТ 1: все 5 узлов доступны     ║");
        
            SendRequest(new Request { Operation = "ClusterReset" });
            SendRequest(new Request { Operation = "ElectLeader" });
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = "Version=10" } });
            Console.WriteLine($"\n  РЕЗУЛЬТАТ: {r.Message} — ожидается CONSENSUS ACHIEVED");
        }

        static void RunExperiment2()
        {
            
            Console.WriteLine("║ ЭКСПЕРИМЕНТ 2: отказ 1 узла (Node 5)    ║");
        
            SendRequest(new Request { Operation = "ClusterReset" });
            SendRequest(new Request { Operation = "ElectLeader" });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 5 } });
            SendRequest(new Request { Operation = "Heartbeat" });
            SendRequest(new Request { Operation = "ElectLeader" }); // переизбрание
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = "Version=11" } });
            Console.WriteLine($"\n  РЕЗУЛЬТАТ: {r.Message} — ожидается CONSENSUS ACHIEVED (4 из 5)");
        }

        static void RunExperiment3()
        {
            
            Console.WriteLine("║ ЭКСПЕРИМЕНТ 3: отказ 2 узлов (4, 5)     ║");
        
            SendRequest(new Request { Operation = "ClusterReset" });
            SendRequest(new Request { Operation = "ElectLeader" });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 4 } });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 5 } });
            SendRequest(new Request { Operation = "Heartbeat" });
            SendRequest(new Request { Operation = "ElectLeader" });
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = "Version=12" } });
            Console.WriteLine($"\n  РЕЗУЛЬТАТ: {r.Message} — ожидается CONSENSUS ACHIEVED (3 из 5)");
        }

        static void RunExperiment4()
        {
            
            Console.WriteLine("║ ЭКСПЕРИМЕНТ 4: отказ 3 узлов (3, 4, 5)  ║");
        
            SendRequest(new Request { Operation = "ClusterReset" });
            SendRequest(new Request { Operation = "ElectLeader" });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 3 } });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 4 } });
            SendRequest(new Request { Operation = "FailNode", Data = new { NodeId = 5 } });
            SendRequest(new Request { Operation = "Heartbeat" });
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = "Version=13" } });
            Console.WriteLine($"\n  РЕЗУЛЬТАТ: {r.Message} — ожидается CONSENSUS NOT ACHIEVED (2 из 5 < 3)");
        }

        static void RunExperiment5_VoteNo()
        {
            
            Console.WriteLine("║ ЭКСПЕРИМЕНТ 5: отрицательное голосование ║");
        
            SendRequest(new Request { Operation = "ClusterReset" });
            SendRequest(new Request { Operation = "ElectLeader" });
            // 3 узла голосуют NO → YES = 2 < 3 → нет консенсуса
            SendRequest(new Request { Operation = "SetVote", Data = new { NodeId = 1, Yes = false } });
            SendRequest(new Request { Operation = "SetVote", Data = new { NodeId = 2, Yes = false } });
            SendRequest(new Request { Operation = "SetVote", Data = new { NodeId = 3, Yes = false } });
            var r = SendRequest(new Request { Operation = "ProposeValue", Data = new { Value = "Version=14" } });
            Console.WriteLine($"\n  РЕЗУЛЬТАТ: {r.Message} — ожидается NOT ACHIEVED (2 YES < 3)");
                }
            }
        }