using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Shared;

namespace Server
{
    public static class Database
    {
        public static DatabaseInstance Primary { get; private set; } = null!;
        public static DatabaseInstance Replica { get; private set; } = null!;

        private static readonly string BaseDir = AppContext.BaseDirectory;

   public static void Initialize()
{
    Console.WriteLine("[DB] Initialize START");
    var primaryPath = Environment.GetEnvironmentVariable("DB_PRIMARY_PATH")
                      ?? Path.Combine(BaseDir, "primary.db");
    var replicaPath = Environment.GetEnvironmentVariable("DB_REPLICA_PATH")
                      ?? Path.Combine(BaseDir, "replica.db");
    Console.WriteLine($"[DB] primary={primaryPath}");
    Console.WriteLine($"[DB] replica={replicaPath}");

    var dir = Path.GetDirectoryName(primaryPath);
    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
    {
        Console.WriteLine($"[DB] создаю директорию {dir}");
        Directory.CreateDirectory(dir);
    }

    Primary = new DatabaseInstance("Primary", primaryPath);
    Replica = new DatabaseInstance("Replica", replicaPath);

    Console.WriteLine("[DB] CreateSchemaAndSeed Primary...");
    CreateSchemaAndSeed(Primary);
    Console.WriteLine("[DB] CreateSchemaAndSeed Replica...");
    CreateSchemaAndSeed(Replica);
    Console.WriteLine("[DB] SyncReplicaFromPrimary...");
    SyncReplicaFromPrimary();
    Console.WriteLine("[DB] Initialize DONE");
}

        private static void CreateSchemaAndSeed(DatabaseInstance inst)
        {
            using var connection = new SqliteConnection(inst.ConnectionString);
            connection.Open();

            string script = @"
                CREATE TABLE IF NOT EXISTS Patients (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    FullName TEXT NOT NULL,
                    Phone TEXT NOT NULL,
                    Email TEXT NOT NULL,
                    BirthDate TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Doctors (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    FullName TEXT NOT NULL,
                    Specialization TEXT NOT NULL,
                    Phone TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Services (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL,
                    Price REAL NOT NULL,
                    Specialization TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Appointments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    PatientId INTEGER NOT NULL,
                    DoctorId INTEGER NOT NULL,
                    ServiceId INTEGER NOT NULL,
                    Date TEXT NOT NULL,
                    Status TEXT NOT NULL,
                    Diagnosis TEXT,
                    IsPaid INTEGER NOT NULL DEFAULT 0
                );
                CREATE TABLE IF NOT EXISTS DoctorSlots (
                    DoctorId INTEGER PRIMARY KEY,
                    AvailableSlots INTEGER NOT NULL
                );
            ";
            using (var cmd = connection.CreateCommand()) { cmd.CommandText = script; cmd.ExecuteNonQuery(); }

            using var check = connection.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM Doctors";
            long count = Convert.ToInt64(check.ExecuteScalar() ?? 0L);
            if (count == 0)
            {
                using var seed = connection.CreateCommand();
                seed.CommandText = @"
                    INSERT INTO Patients (FullName, Phone, Email, BirthDate) VALUES 
                        ('Угоренко Виктория', '+375-33-123-45-67', 'vikaa@mail.ru', '2006-05-15'),
                        ('Кирпиченко Назар', '+375-44-234-56-78', 'nazar@mail.ru', '2013-08-20');
                    INSERT INTO Doctors (FullName, Specialization, Phone) VALUES
                        ('Декстер', 'Терапевт', '+375-29-345-67-89'),
                        ('Вероника', 'Кардиолог', '+375-33-456-78-90'),
                        ('Барковский', 'Невролог', '+375-44-567-89-01');
                    INSERT INTO Services (Name, Price, Specialization) VALUES
                        ('Первичный приём терапевта', 50.00, 'Терапевт'),
                        ('Приём кардиолога', 80.00, 'Кардиолог'),
                        ('Приём невролога', 75.00, 'Невролог');
                    INSERT INTO DoctorSlots (DoctorId, AvailableSlots) VALUES (1, 10), (2, 10), (3, 10);
                ";
                seed.ExecuteNonQuery();
            }
        }
        
        public static List<Patient> GetPatients(DatabaseInstance inst)
        {
            var result = new List<Patient>();
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, FullName, Phone, Email, BirthDate FROM Patients";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                result.Add(new Patient
                {
                    Id = r.GetInt32(0),
                    FullName = r.GetString(1),
                    Phone = r.GetString(2),
                    Email = r.GetString(3),
                    BirthDate = DateTime.Parse(r.GetString(4))
                });
            }
            return result;
        }

        public static List<Doctor> GetDoctors(DatabaseInstance inst)
        {
            var result = new List<Doctor>();
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, FullName, Specialization, Phone FROM Doctors";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                result.Add(new Doctor
                {
                    Id = r.GetInt32(0),
                    FullName = r.GetString(1),
                    Specialization = r.GetString(2),
                    Phone = r.GetString(3)
                });
            }
            return result;
        }

        public static List<Service> GetServices(DatabaseInstance inst, string? spec = null)
        {
            var result = new List<Service>();
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            if (spec == null)
                cmd.CommandText = "SELECT Id, Name, Price, Specialization FROM Services";
            else
            {
                cmd.CommandText = "SELECT Id, Name, Price, Specialization FROM Services WHERE Specialization=@s";
                cmd.Parameters.AddWithValue("@s", spec);
            }
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                result.Add(new Service
                {
                    Id = r.GetInt32(0),
                    Name = r.GetString(1),
                    Price = (decimal)r.GetDouble(2),
                    Specialization = r.GetString(3)
                });
            }
            return result;
        }

        public static int GetAvailableSlotsFrom(DatabaseInstance inst, int doctorId)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT AvailableSlots FROM DoctorSlots WHERE DoctorId=@d";
            cmd.Parameters.AddWithValue("@d", doctorId);
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }

        public static int GetAppointmentsCountFrom(DatabaseInstance inst)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Appointments";
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }

        //  ИЗМЕНЕНИЕ
        public static bool TryReserveSlotOn(DatabaseInstance inst, int doctorId)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"UPDATE DoctorSlots SET AvailableSlots = AvailableSlots - 1 
                                WHERE DoctorId=@d AND AvailableSlots > 0";
            cmd.Parameters.AddWithValue("@d", doctorId);
            return cmd.ExecuteNonQuery() > 0;
        }

        public static void SetSlotsOn(DatabaseInstance inst, int doctorId, int value)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE DoctorSlots SET AvailableSlots=@v WHERE DoctorId=@d";
            cmd.Parameters.AddWithValue("@v", value);
            cmd.Parameters.AddWithValue("@d", doctorId);
            cmd.ExecuteNonQuery();
        }

        public static Patient RegisterPatientOn(DatabaseInstance inst, Patient p)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO Patients (FullName,Phone,Email,BirthDate) 
                                VALUES (@n,@p,@e,@b); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("@n", p.FullName);
            cmd.Parameters.AddWithValue("@p", p.Phone);
            cmd.Parameters.AddWithValue("@e", p.Email);
            cmd.Parameters.AddWithValue("@b", p.BirthDate.ToString("yyyy-MM-dd"));
            p.Id = Convert.ToInt32(cmd.ExecuteScalar());
            return p;
        }

        public static int InsertAppointmentOn(DatabaseInstance inst, int patientId, int doctorId, int serviceId, DateTime date)
        {
            using var conn = new SqliteConnection(inst.ConnectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO Appointments (PatientId, DoctorId, ServiceId, Date, Status, IsPaid)
                                VALUES (@p,@d,@s,@dt,'Created',0); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("@p", patientId);
            cmd.Parameters.AddWithValue("@d", doctorId);
            cmd.Parameters.AddWithValue("@s", serviceId);
            cmd.Parameters.AddWithValue("@dt", date.ToString("yyyy-MM-dd HH:mm:ss"));
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public static void ResetSlotsBoth(int doctorId, int value)
        {
            SetSlotsOn(Primary, doctorId, value);
            SetSlotsOn(Replica, doctorId, value);
        }

        //  РЕПЛИКАЦИЯ
        public static bool ReplicateSlotChange(int doctorId, int newValue, Action<string> log)
        {
            if (!Replica.IsAvailable)
            {
                log("[REPLICATION] Replica → UNAVAILABLE, изменение отложено до recovery");
                return false;
            }
            try
            {
                log($"[REPLICATION] START DoctorId={doctorId} Primary → Replica");
                SetSlotsOn(Replica, doctorId, newValue);
                log($"[REPLICATION] SUCCESS Replica.AvailableSlots = {newValue}");
                return true;
            }
            catch (Exception ex)
            {
                log($"[REPLICATION] ERROR: {ex.Message}");
                return false;
            }
        }

        public static void SyncReplicaFromPrimary()
        {
            CopyTable(Primary, Replica, "DoctorSlots");
            CopyTable(Primary, Replica, "Patients");
            CopyTable(Primary, Replica, "Appointments");
        }

        public static void SyncPrimaryFromReplica()
        {
            CopyTable(Replica, Primary, "DoctorSlots");
            CopyTable(Replica, Primary, "Patients");
            CopyTable(Replica, Primary, "Appointments");
        }

        private static void CopyTable(DatabaseInstance src, DatabaseInstance dst, string table)
        {
            using var srcConn = new SqliteConnection(src.ConnectionString);
            using var dstConn = new SqliteConnection(dst.ConnectionString);
            srcConn.Open(); dstConn.Open();

            string columns = table switch
            {
                "DoctorSlots"  => "DoctorId,AvailableSlots",
                "Patients"     => "Id,FullName,Phone,Email,BirthDate",
                "Appointments" => "Id,PatientId,DoctorId,ServiceId,Date,Status,Diagnosis,IsPaid",
                _ => throw new ArgumentException(table)
            };

            var rows = new List<object?[]>();
            using (var read = srcConn.CreateCommand())
            {
                read.CommandText = $"SELECT {columns} FROM {table}";
                using var r = read.ExecuteReader();
                while (r.Read())
                {
                    var vals = new object?[r.FieldCount];
                    for (int i = 0; i < r.FieldCount; i++) vals[i] = r.IsDBNull(i) ? null : r.GetValue(i);
                    rows.Add(vals);
                }
            }

            using var tx = dstConn.BeginTransaction();
            using (var del = dstConn.CreateCommand())
            {
                del.Transaction = tx;
                del.CommandText = $"DELETE FROM {table}";
                del.ExecuteNonQuery();
            }
            var names = columns.Split(',');
            foreach (var row in rows)
            {
                using var ins = dstConn.CreateCommand();
                ins.Transaction = tx;
                var paramNames = names.Select((_, i) => $"@p{i}").ToArray();
                ins.CommandText = $"INSERT INTO {table} ({columns}) VALUES ({string.Join(",", paramNames)})";
                for (int i = 0; i < names.Length; i++)
                    ins.Parameters.AddWithValue($"@p{i}", row[i] ?? DBNull.Value);
                ins.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }
}