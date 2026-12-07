using System;
using System.Collections.Generic;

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

    public class UserAccount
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
}
