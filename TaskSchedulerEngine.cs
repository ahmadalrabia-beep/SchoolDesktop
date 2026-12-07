using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SchoolServerApp
{
    public static class TaskSchedulerEngine
    {
        private static readonly string TasksFile = Path.Combine(@"C:\SchoolServer\data", "schedules.json");
        public static List<ScheduledTask> Tasks { get; private set; } = new();
        private static readonly object lockObj = new();

        public static void Init()
        {
            Directory.CreateDirectory(@"C:\SchoolServer\data");
            if (File.Exists(TasksFile))
            {
                try { Tasks = JsonSerializer.Deserialize<List<ScheduledTask>>(File.ReadAllText(TasksFile)) ?? new(); }
                catch { Tasks = new(); }
            }
            if (Tasks.Count == 0)
            {
                Tasks.Add(new ScheduledTask { title = "تنبيه الاستعداد للصلاة", time_hhmm = "11:55", mode = "text", content = "حان الآن موعد الاستعداد لأداء صلاة الظهر، يرجى التوجه إلى المصلى بهدوء.", duration = 90, enabled = false });
                Save();
            }

            Task.Run(async () =>
            {
                while (true)
                {
                    try { await CheckAndRunAsync(); } catch { }
                    await Task.Delay(15000);
                }
            });
        }

        public static void Save()
        {
            lock (lockObj)
            {
                File.WriteAllText(TasksFile, JsonSerializer.Serialize(Tasks, new JsonSerializerOptions { WriteIndented = true }));
            }
        }

        private static async Task CheckAndRunAsync()
        {
            var nowDt = DateTime.Now;
            string hhmm = nowDt.ToString("HH:mm");
            string today = nowDt.ToString("yyyy-MM-dd");

            List<ScheduledTask> due;
            lock (lockObj)
            {
                due = Tasks.Where(t => t.enabled && t.time_hhmm == hhmm && t.last_run_date != today).ToList();
                foreach (var t in due) t.last_run_date = today;
                if (due.Count > 0) Save();
            }

            foreach (var task in due)
            {
                long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string audioPath = "";
                string content = task.content;
                string mode = task.mode;

                if (mode == "text") audioPath = await VoiceGenerator.CreateSpeechAsync(content, ts, 0);
                else if (mode == "live") { var ex = await MediaExtractor.PrepareLinkAsync(content, ts); mode = ex.mode; content = ex.content; }

                foreach (var r in Store.Rooms.Values)
                {
                    r.mode = mode; r.content = content; r.audio = audioPath;
                    r.duration = task.duration; r.sender = $"⏰ جدولة تلقائية ({task.title})"; r.updated_at = ts;
                }
                Store.Save();
            }
        }
    }
}
