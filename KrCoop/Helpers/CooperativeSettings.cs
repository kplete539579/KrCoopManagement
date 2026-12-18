using System;
using System.IO;
using System.Text.Json;

namespace KrCoop.Helpers
{
    public class CooperativeProfile
    {
        public string CooperativeName { get; set; } = "KR Multi-Purpose Cooperative";
        public string OfficeAddress { get; set; } = "Main Office · Tagum City, Davao del Norte, Philippines";
        public string ContactNumber { get; set; } = "Tel: (084) 216-0000 · Email: info@krcoop.local";
        public string RegistrationNote { get; set; } = "CDA Reg. No. 9520-11000000 · Non-VAT";
    }

    /// <summary>
    /// Loads and saves editable cooperative profile details from coop_settings.json next to the executable.
    /// </summary>
    public static class CooperativeSettings
    {
        private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "coop_settings.json");

        public static CooperativeProfile Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    var defaults = new CooperativeProfile();
                    string jsonOut = JsonSerializer.Serialize(defaults, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(SettingsPath, jsonOut);
                    return defaults;
                }

                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<CooperativeProfile>(json) ?? new CooperativeProfile();
            }
            catch
            {
                return new CooperativeProfile();
            }
        }
    }
}
