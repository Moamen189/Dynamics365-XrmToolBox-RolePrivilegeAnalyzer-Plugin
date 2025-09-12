using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RolePrivilegeAnalyzer
{
    public class RolePrivilegeService
    {
        private readonly IOrganizationService _service;
        private static Dictionary<Guid, string> _privilegeCache; // cached privileges

        public RolePrivilegeService(IOrganizationService service)
        {
            _service = service;
        }

        public List<RolePrivilegeMatrix> LoadRolesAndPrivileges()
        {
            // Step 1: Get only unmanaged roles
            var roles = RetrieveAll("role", new ColumnSet("roleid", "name", "solutionid"))
                //.Where(r => r.GetAttributeValue<Guid?>("solutionid") == Guid.Empty) // unmanaged only
                .ToList();

            // Step 2: Load role-privileges mapping (all)
            var allRolePrivileges = RetrieveAll("roleprivileges",
                new ColumnSet("roleid", "privilegedepthmask", "privilegeid"));

            var rolePrivilegeLookup = allRolePrivileges
                .GroupBy(rp => rp.GetAttributeValue<Guid>("roleid"))
                .ToDictionary(g => g.Key, g => g.ToList());

            // Step 3: Build privilege dictionary cache once
            if (_privilegeCache == null)
            {
                _privilegeCache = BuildPrivilegeDictionary();
            }

            // Step 4: Thread-safe list
            var data = new ConcurrentBag<RolePrivilegeMatrix>();

            // Step 5: Parallel processing for performance
            Parallel.ForEach(roles, role =>
            {
                var roleId = role.Id;
                var roleName = role.GetAttributeValue<string>("name");
                var privilegesDict = new Dictionary<string, string>();

                if (rolePrivilegeLookup.TryGetValue(roleId, out var rolePrivs))
                {
                    foreach (var rp in rolePrivs)
                    {
                        var privilegeId = rp.GetAttributeValue<Guid>("privilegeid");
                        var depthMask = rp.GetAttributeValue<int>("privilegedepthmask");

                        string privilegeName = _privilegeCache.ContainsKey(privilegeId)
                            ? _privilegeCache[privilegeId]
                            : privilegeId.ToString();

                        privilegesDict[privilegeName] = MapDepthMask(depthMask);
                    }
                }

                data.Add(new RolePrivilegeMatrix
                {
                    RoleName = roleName,
                    Privileges = privilegesDict
                });
            });

            return data.ToList();
        }

        private Dictionary<Guid, string> BuildPrivilegeDictionary()
        {
            var dict = new Dictionary<Guid, string>();
            var req = new RetrieveAllEntitiesRequest
            {
                EntityFilters = EntityFilters.Privileges,
                RetrieveAsIfPublished = true
            };
            var resp = (RetrieveAllEntitiesResponse)_service.Execute(req);

            foreach (var entity in resp.EntityMetadata.Where(e => e.IsCustomEntity == true))
            {
                foreach (var priv in entity.Privileges)
                {
                    dict[priv.PrivilegeId] = $"{entity.LogicalName}.{priv.Name}";
                }
            }

            return dict;
        }

        private string MapDepthMask(int depthMask)
        {
            switch (depthMask)
            {
                case 1: return "User";
                case 2: return "Business Unit";
                case 4: return "Child BU";
                case 8: return "Organization";
                default: return "None";
            }
        }

        private List<Entity> RetrieveAll(string entityName, ColumnSet columnSet)
        {
            var result = new List<Entity>();
            var qe = new QueryExpression(entityName)
            {
                ColumnSet = columnSet,
                PageInfo = new PagingInfo
                {
                    Count = 5000,
                    PageNumber = 1
                }
            };

            while (true)
            {
                var resp = _service.RetrieveMultiple(qe);
                result.AddRange(resp.Entities);

                if (!resp.MoreRecords) break;

                qe.PageInfo.PageNumber++;
                qe.PageInfo.PagingCookie = resp.PagingCookie;
            }

            return result;
        }
    }
}
