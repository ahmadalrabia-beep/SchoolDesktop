using System;
using System.Linq;

namespace SchoolServerApp
{
    public static class EzvizPresets
    {
        public static void LoadInitialCameras()
        {
            string prefix = Store.LocalIP.Contains('.') ? Store.LocalIP[..(Store.LocalIP.LastIndexOf('.') + 1)] : "10.5.50.";
            var items = new (string ipEnd, string code, string serial, string name)[]
            {
                ("36", "", "DVR-ANALOG-36", "مسجل كاميرات الدور (DVR Analog)"),
                ("60", "Tt11711t", "NVR-DAHUA-60", "مسجل الكاميرات الخارجية (Dahua NVR)"),
                ("68", "Tt11711t", "NVR-HIK-68", "مسجل كاميرات هيكفيجين (1)"),
                ("238", "Tt11711t", "NVR-HIK-238", "مسجل كاميرات هيكفيجين (2)"),
                ("191", "FQCKHW", "G48046690", "L-203"),
                ("234", "AUDMEN", "G48044960", "I-101"),
                ("239", "TSKSME", "G48044962", "J-102"),
                ("168", "ULQYVM", "G48046635", "B-104"),
                ("159", "OBGBCS", "G48046674", "E-105"),
                ("170", "HBXBES", "G48046546", "D-106"),
                ("157", "HZIMJU", "G48046676", "C-107"),
                ("179", "YULLJV", "G48046432", "A-103"),
                ("233", "UZGKDF", "G48044931", "Y-202"),
                ("200", "XSBAHP", "G48044920", "U-201"),
                ("164", "EKKEHU", "G48046574", "M-204"),
                ("207", "HMRVZK", "G48044972", "K-206"),
                ("210", "QONEVA", "G48046547", "N-205"),
                ("181", "HITCAZ", "G48045020", "T-306"),
                ("209", "OLUSRG", "G48044953", "S-305"),
                ("251", "LGWECR", "G48046538", "R-304"),
                ("178", "BKCJIW", "G48046483", "Q-303"),
                ("154", "XCPBQL", "G46437698", "P-302"),
                ("166", "CUEMWE", "G48046565", "O-301"),
                ("183", "MRRYUV", "G48044964", "H"),
                ("37", "", "F60809819", "Emergency exit 2"),
                ("2", "", "AB9437749", "Emergency exit 1"),
                ("143", "JXLEQS", "K68906748", "School queue"),
                ("172", "XLKNCZ", "K68906724", "Sinan's office"),
                ("146", "GFXPFC", "K68906629", "the library"),
                ("35", "", "D7520279", "Outdoor playground"),
                ("22", "", "D7520283", "Gym corner 1"),
                ("32", "", "D7520222", "Gym corner 2"),
                ("139", "YCHVOH", "L07300010", "The outer square"),
                ("142", "ANMYXF", "K68906764", "Fingerprint device"),
                ("33", "", "B0801561", "GYM INSIDE"),
                ("148", "KBJVOM", "BF8415456", "صالة كمال الأجسام"),
                ("127", "YQIDSL", "BF8415432", "معمل الفيزياء"),
                ("161", "DPFNIL", "BF8415119", "معمل الكيمياء"),
                ("248", "DMOQIY", "BF8415102", "المكتبة 2"),
                ("185", "INOVSA", "BF8415501", "المكتبة 1"),
                ("250", "BQCURS", "BF8415537", "القاعدة بجانب قاعة الضيافة"),
                ("249", "NRCGJI", "BF8415332", "قاعة الضيافة"),
                ("221", "JCLBBI", "BF8415097", "قاعة السنان الداخلية"),
                ("247", "DNZSLM", "BF8415184", "G-207"),
                ("78", "AVCTLL", "BF8415130", "F-307"),
                ("66", "FVXJLZ", "BF8415235", "معمل الحاسب W"),
                ("20", "Tt11711t", "F60809874", "corner Out Side"),
                ("190", "Tt11711t", "BG9090238", "دورة المياه الدور الثاني 1"),
                ("123", "Tt11711t", "BG9090211", "دورة المياه الدور الثاني 2"),
                ("61", "Tt11711t", "7B01902PAG8DA8A", "بوابة المدرسة الثانوية"),
                ("13", "Tt11711t", "7B01902PAGE3254", "غرفة حارس المدرسة"),
                ("5", "Tt11711t", "7B01902PAG6A8C7", "جهة الشرق"),
                ("14", "Tt11711t", "7B01902PAG1DC3F", "جهة الشرق 2"),
                ("17", "Tt11711t", "7B01902PAG46752", "بوابة المدرسة الأساسية"),
                ("15", "Tt11711t", "7B01902PAG3F331", "بوابة المدرسة الأساسية 2"),
                ("16", "Tt11711t", "7B01902PAG1788A", "جهة الشمال"),
                ("3", "Tt11711t", "7B01902PAG1B157", "مدخل سكن حارس المدرسة"),
                ("21", "Tt11711t", "7B01902PAG061F3", "جهة الغرب"),
                ("23", "Tt11711t", "7B01902PAGE0411", "جهة الجنوب"),
                ("19", "Tt11711t", "7B01902PAGB7C39", "جهة الغرب 2"),
                ("25", "Tt11711t", "7B01902PAGCA4D3", "جهة الجنوب 2"),
                ("26", "Tt11711t", "7B01902PAG3DA54", "جهة الجنوب 3"),
                ("41", "Tt11711t", "7B01902PAG51B8E", "بوابة المدرسة الأساسية 3")
            };

            foreach (var it in items)
            {
                string fullIp = prefix + it.ipEnd;
                string snKey = "SN_" + it.serial;

                // الأولوية للنسخة التي تحمل الماك أدرس الحقيقي
                var realCam = Store.Cameras.Values.FirstOrDefault(c =>
                    !c.mac_address.StartsWith("SN_") &&
                    (c.serial_number == it.serial || c.ip_address == fullIp));

                if (realCam != null)
                {
                    realCam.name = it.name;
                    realCam.serial_number = it.serial;
                    realCam.ip_address = fullIp;
                    if (!string.IsNullOrEmpty(it.code)) realCam.password = it.code;

                    // حذف النسخة الوهمية SN_ وأي تكرار آخر بنفس IP أو السيريال
                    foreach (var dup in Store.Cameras.Values.Where(c => c.mac_address != realCam.mac_address && (c.serial_number == it.serial || c.ip_address == fullIp)).ToList())
                        Store.Cameras.TryRemove(dup.mac_address, out _);
                }
                else if (!Store.Cameras.ContainsKey(snKey))
                {
                    Store.Cameras[snKey] = new CameraDevice
                    {
                        mac_address = snKey,
                        serial_number = it.serial,
                        name = it.name,
                        ip_address = fullIp,
                        password = it.code
                    };
                }
            }
        }
    }
}
