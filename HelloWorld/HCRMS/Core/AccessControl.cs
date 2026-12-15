using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HCRMS.Core
{
    // Figma redesign - demo staff sign-in and role permissions.
    // This is an academic demo: access codes live in access-codes.json (stored as hashes),
    // not in the code, and no patient information is involved.

    public enum StaffRole
    {
        HealthcareAssistant,
        Nurse,
        Administrator
    }

    public enum Permission
    {
        ViewMonitoring,
        AcknowledgeAlarms,
        ControlEquipment,
        EditThresholds
    }

    // Who may do what (Figma Settings > Role permissions)
    public static class AccessPolicy
    {
        public static bool Allows(StaffRole role, Permission permission)
        {
            return permission switch
            {
                Permission.ViewMonitoring => true,
                Permission.AcknowledgeAlarms => role is StaffRole.Nurse or StaffRole.Administrator,
                Permission.ControlEquipment => role is StaffRole.Nurse or StaffRole.Administrator,
                Permission.EditThresholds => role == StaffRole.Administrator,
                _ => false
            };
        }
    }

    // The signed-in staff member
    public sealed class UserSession
    {
        public StaffRole Role { get; }
        public DateTime SignedInAt { get; }

        public UserSession(StaffRole role)
        {
            Role = role;
            SignedInAt = DateTime.Now;
        }

        public bool Can(Permission permission) => AccessPolicy.Allows(Role, permission);

        // Name written to the audit logs (UserRole column)
        public string RoleName => NameOf(Role);

        public string Initial => Role switch
        {
            StaffRole.Nurse => "N",
            StaffRole.HealthcareAssistant => "H",
            _ => "A"
        };

        public string SessionTitle => Role switch
        {
            StaffRole.Nurse => "Nurse session",
            StaffRole.HealthcareAssistant => "Assistant session",
            _ => "Admin session"
        };

        public string StaffGroup => Role switch
        {
            StaffRole.Nurse => "Clinical staff",
            StaffRole.HealthcareAssistant => "Room monitoring",
            _ => "Administrator"
        };

        public string AccessLevel => Role switch
        {
            StaffRole.Nurse => "Monitoring and equipment control",
            StaffRole.HealthcareAssistant => "View only",
            _ => "System configuration"
        };

        public static string NameOf(StaffRole role) => role switch
        {
            StaffRole.Nurse => "Nurse",
            StaffRole.HealthcareAssistant => "Healthcare Assistant",
            _ => "Administrator"
        };
    }

    // Thrown when a signed-in role tries a command it is not allowed to run
    public class PermissionDeniedException : Exception
    {
        public PermissionDeniedException(string message) : base(message) { }
    }

    // Checks demo access codes against the SHA-256 hashes in access-codes.json
    public sealed class AccessCodes
    {
        private const string Salt = "HCRMS-demo:";
        private readonly Dictionary<StaffRole, string> hashes;

        private AccessCodes(Dictionary<StaffRole, string> hashes)
        {
            this.hashes = hashes;
        }

        public static string FileName => "access-codes.json";

        // Returns null when the file is missing or unreadable, so the sign-in screen can say so
        public static AccessCodes? Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
                if (raw == null)
                    return null;

                Dictionary<StaffRole, string> parsed = new Dictionary<StaffRole, string>();
                foreach (var pair in raw)
                {
                    if (Enum.TryParse(pair.Key, true, out StaffRole role))
                        parsed[role] = pair.Value.Trim().ToLowerInvariant();
                }
                return parsed.Count > 0 ? new AccessCodes(parsed) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string Hash(string code)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(Salt + code));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        // A code is six digits; the comparison takes the same time whatever the input
        public bool Verify(StaffRole role, string code)
        {
            if (code.Length != 6 || !code.All(char.IsDigit) || !hashes.TryGetValue(role, out string? expected))
                return false;

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Hash(code)), Encoding.ASCII.GetBytes(expected));
        }
    }
}
