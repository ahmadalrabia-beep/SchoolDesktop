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
        public string mac_address { get; set; } = "";
        public string mode { get; set; } = "idle";
        public string content { get; set; } = "";
        public string audio { get; set; } = "";
        public int duration { get; set; } = 0;
        public string sender { get; set; } = "غرفة التحكم";
        public long last_seen { get; set; }
        public long updated_at { get; set; }
    }


    public class AppUser
    {
        public string username { get; set; } = "";
        public string password { get; set; } = "";
        public string full_name { get; set; } = "";
        public string role { get; set; } = "";
    }

    public static class Store
    {
        public static ConcurrentDictionary<int, Room> Rooms = new();
        public static List<AppUser> Users = new();
        public static string BaseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SchoolServer");
        public static string DataFile = Path.Combine(BaseDir, "rooms.json");
        public static string UsersFile = Path.Combine(BaseDir, "users.json");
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
            if (File.Exists(UsersFile))
            {
                Users = JsonSerializer.Deserialize<List<AppUser>>(File.ReadAllText(UsersFile)) ?? new();
            }
            if (Users.Count == 0)
            {
                Users.Add(new AppUser { username = "admin", password = "123", full_name = "مدير المدرسة", role = "المدير" });
                Users.Add(new AppUser { username = "wakeel", password = "123", full_name = "وكيل المدرسة", role = "الوكيل" });
                Users.Add(new AppUser { username = "morshed", password = "123", full_name = "المرشد الطلابي", role = "المرشد الطلابي" });
                SaveUsers();
            }
        }

        public static void Save() => File.WriteAllText(DataFile, JsonSerializer.Serialize(Rooms.Values.ToList()));
        public static void SaveUsers() => File.WriteAllText(UsersFile, JsonSerializer.Serialize(Users));
    }
}
