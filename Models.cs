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
        public string app_version { get; set; } = "قديم";
        public string mode { get; set; } = "idle";
        public string content { get; set; } = "";
        public string audio { get; set; } = "";
        public int duration { get; set; } = 0;
        public string sender { get; set; } = "غرفة التحكم";
        public long last_seen { get; set; }
        public long updated_at { get; set; }
    }


    public class ProjectorDevice
    {
        public string mac_address { get; set; } = "";
        public string name { get; set; } = "";
        public string ip_address { get; set; } = "";
        public string status_text { get; set; } = "🔴 منقطع الاتصال";
        public string power_state { get; set; } = "offline";
        public string source_code { get; set; } = "";
        public bool was_teacher_usb { get; set; } = false;
        public long last_seen { get; set; }
    }

    public class CameraDevice
    {
        public string mac_address { get; set; } = "";
        public string serial_number { get; set; } = "";
        public string name { get; set; } = "";
        public string ip_address { get; set; } = "";
        public string password { get; set; } = "";
        public string linked_proj_mac { get; set; } = "";
        public bool auto_power_proj { get; set; } = false;
        public string status_text { get; set; } = "⏳ بانتظار الفحص";
        public bool is_online { get; set; } = false;
        public long last_seen { get; set; }
    }

    public class AdminSession
    {
        public string key { get; set; } = "";
        public string user_title { get; set; } = "";
        public string device_type { get; set; } = "";
        public string device_name { get; set; } = "";
        public string device_ip { get; set; } = "";
        public string mac_address { get; set; } = "";
        public long last_seen { get; set; }
    }

    public class AppUser
    {
        public string username { get; set; } = "";
        public string password { get; set; } = "";
        public string full_name { get; set; } = "";
        public string role { get; set; } = "";
    }

    public class ScheduledTask
    {
        public string id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string title { get; set; } = "";
        public string time_hhmm { get; set; } = "06:45";
        public string mode { get; set; } = "text";
        public string content { get; set; } = "";
        public int duration { get; set; } = 60;
        public bool enabled { get; set; } = true;
        public string last_run_date { get; set; } = "";
    }

    public static class Store
    {
        public static readonly string BaseDir = @"C:\SchoolServer\data";
        public static readonly string UploadsDir = Path.Combine(BaseDir, "uploads");
        private static readonly string RoomsFile = Path.Combine(BaseDir, "rooms.json");
        private static readonly string ProjectorsFile = Path.Combine(BaseDir, "projectors.json");
        private static readonly string CamerasFile = Path.Combine(BaseDir, "cameras.json");
        private static readonly string UsersFile = Path.Combine(BaseDir, "users.json");

        public static ConcurrentDictionary<int, Room> Rooms { get; private set; } = new();
        public static ConcurrentDictionary<string, ProjectorDevice> Projectors { get; private set; } = new();
        public static ConcurrentDictionary<string, CameraDevice> Cameras { get; private set; } = new();
        public static ConcurrentDictionary<string, AdminSession> ActiveAdmins { get; private set; } = new();
        public static List<AppUser> Users { get; private set; } = new();
        public static string LocalIP { get; private set; } = "127.0.0.1";
        private static readonly object lockObj = new();

        public static void Init()
        {
            Directory.CreateDirectory(UploadsDir);
            LocalIP = DetectLocalIP();
            if (File.Exists(RoomsFile))
            {
                try { var list = JsonSerializer.Deserialize<List<Room>>(File.ReadAllText(RoomsFile)) ?? new(); foreach (var r in list) Rooms[r.id] = r; }
                catch { Rooms = new(); }
            }
            if (File.Exists(ProjectorsFile))
            {
                try { var plist = JsonSerializer.Deserialize<List<ProjectorDevice>>(File.ReadAllText(ProjectorsFile)) ?? new(); foreach (var p in plist) Projectors[p.mac_address] = p; }
                catch { Projectors = new(); }
            }
            if (File.Exists(CamerasFile))
            {
                try { var clist = JsonSerializer.Deserialize<List<CameraDevice>>(File.ReadAllText(CamerasFile)) ?? new(); foreach (var c in clist) Cameras[c.mac_address] = c; }
                catch { Cameras = new(); }
            }
            if (Cameras.Count == 0)
            {
                EzvizPresets.LoadInitialCameras();
                SaveCameras();
            }
            if (File.Exists(UsersFile))
            {
                try { Users = JsonSerializer.Deserialize<List<AppUser>>(File.ReadAllText(UsersFile)) ?? new(); }
                catch { Users = new(); }
            }
            if (Users.Count == 0)
            {
                Users.AddRange(new[]
                {
                    new AppUser { username = "admin", password = "123", full_name = "مدير المدرسة", role = "الإدارة العامة" },
                    new AppUser { username = "wakeel", password = "123", full_name = "وكيل المدرسة", role = "وكالة شؤون الطلاب" },
                    new AppUser { username = "morshed", password = "123", full_name = "المرشد الطلابي", role = "التوجيه والإرشاد" }
                });
                SaveUsers();
            }
        }

        public static void Save() { lock (lockObj) File.WriteAllText(RoomsFile, JsonSerializer.Serialize(Rooms.Values.OrderBy(r => r.id).ToList(), new JsonSerializerOptions { WriteIndented = true })); }
        public static void SaveProjectors() { lock (lockObj) File.WriteAllText(ProjectorsFile, JsonSerializer.Serialize(Projectors.Values.OrderBy(p => p.name).ToList(), new JsonSerializerOptions { WriteIndented = true })); }
        public static void SaveCameras() { lock (lockObj) File.WriteAllText(CamerasFile, JsonSerializer.Serialize(Cameras.Values.OrderBy(c => c.name).ToList(), new JsonSerializerOptions { WriteIndented = true })); }
        public static void SaveUsers() { lock (lockObj) File.WriteAllText(UsersFile, JsonSerializer.Serialize(Users, new JsonSerializerOptions { WriteIndented = true })); }

        private static string DetectLocalIP()
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint ep) return ep.Address.ToString();
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
