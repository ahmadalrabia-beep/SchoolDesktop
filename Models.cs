using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace SchoolServerApp
{
    public class Room
    {
        public int id { get; set; }
        public string name { get; set; } = "";
        public string device_ip { get; set; } = "";
        public string mode { get; set; } = "idle";
        public string content { get; set; } = "";
        public long last_seen { get; set; }
        public long updated_at { get; set; }
    }

    public static class Store
    {
        public static ConcurrentDictionary<int, Room> Rooms = new();
        public static string BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SchoolServer");
        public static string DataFile = Path.Combine(BaseDir, "rooms.json");
        public static string UploadsDir = Path.Combine(BaseDir, "uploads");
        public static string LocalIP = "127.0.0.1";

        public static void Init()
        {
            Directory.CreateDirectory(BaseDir);
            Directory.CreateDirectory(UploadsDir);
            foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork && !ip.ToString().StartsWith("172."))
                { LocalIP = ip.ToString(); break; }
            }
            if (File.Exists(DataFile))
            {
                var list = JsonSerializer.Deserialize<List<Room>>(File.ReadAllText(DataFile));
                if (list != null) foreach (var r in list) Rooms[r.id] = r;
            }
        }

        public static void Save() => File.WriteAllText(DataFile, JsonSerializer.Serialize(Rooms.Values.ToList()));
    }
}
