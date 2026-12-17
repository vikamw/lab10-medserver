using System;

namespace Server
{
    public enum DbState { AVAILABLE, UNAVAILABLE }

    public class DatabaseInstance
    {
        public string Name { get; }

        public string DbPath { get; }  
        public string ConnectionString { get; }
        public DbState State { get; set; } = DbState.AVAILABLE;

        public DatabaseInstance(string name, string dbPath)
        {
            Name = name;
            DbPath = dbPath;
            ConnectionString = $"Data Source={dbPath}";
        }

        public bool IsAvailable => State == DbState.AVAILABLE;
    }
}