using System.Collections.Generic;

namespace RolePrivilegeAnalyzer
{
    public class RolePrivilegeMatrix
    {
        public string RoleName { get; set; }
        public Dictionary<string, string> Privileges { get; set; } = new Dictionary<string, string>();
    }
}
