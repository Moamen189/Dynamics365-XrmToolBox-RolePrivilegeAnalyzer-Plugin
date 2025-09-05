using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RolePrivilegeAnalyzer
{
    public class RolePrivilegeService
    {
        private readonly IOrganizationService _service;

        public RolePrivilegeService(IOrganizationService service)
        {
            _service = service;
        }

        public List<RolePrivilegeMatrix> LoadRolesAndPrivileges()
        {
            var privilegesAll = _service.RetrieveMultiple(new QueryExpression("privilege")
            {
                ColumnSet = new ColumnSet("privilegeid", "name")
            });

            var privilegeDict = privilegesAll.Entities.ToDictionary(
                p => p.Id,
                p => p.GetAttributeValue<string>("name")
            );

            var roles = _service.RetrieveMultiple(new QueryExpression("role")
            {
                ColumnSet = new ColumnSet("roleid", "name")
            });

            List<RolePrivilegeMatrix> data = new List<RolePrivilegeMatrix>();

            foreach (var role in roles.Entities)
            {
                var roleId = role.Id;
                var roleName = role.GetAttributeValue<string>("name");

                var rolePrivileges = _service.RetrieveMultiple(new QueryExpression("roleprivileges")
                {
                    ColumnSet = new ColumnSet("privilegedepthmask", "privilegeid"),
                    Criteria =
                    {
                        Conditions =
                        {
                            new ConditionExpression("roleid", ConditionOperator.Equal, roleId)
                        }
                    }
                });

                var privilegesDict = new Dictionary<string, string>();

                foreach (var rp in rolePrivileges.Entities)
                {
                    var privilegeId = rp.GetAttributeValue<Guid>("privilegeid");
                    var depthMask = rp.GetAttributeValue<int>("privilegedepthmask");

                    string privilegeName = privilegeDict.ContainsKey(privilegeId) ? privilegeDict[privilegeId] : privilegeId.ToString();
                    string depthName = MapDepthMask(depthMask);

                    privilegesDict[privilegeName] = depthName;
                }

                data.Add(new RolePrivilegeMatrix
                {
                    RoleName = roleName,
                    Privileges = privilegesDict
                });
            }

            return data;
        }

        private string MapDepthMask(int depthMask)
        {
            switch (depthMask)
            {
                case 1:
                    return "User";
                case 2:
                    return "Business Unit";
                case 4:
                    return "Child BU";
                case 8:
                    return "Organization";
                default:
                    return "None";
            }
        }

    }
}
