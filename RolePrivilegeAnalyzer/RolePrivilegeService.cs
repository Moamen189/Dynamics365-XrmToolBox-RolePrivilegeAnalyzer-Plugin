using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RolePrivilegeAnalyzer
{
    public class RolePrivilegeService
    {
        private readonly IOrganizationService _service;

        
        private static Dictionary<int, string> _customEntitiesCache;

        public RolePrivilegeService(IOrganizationService service)
        {
            _service = service;
        }

        public List<RolePrivilegeMatrix> LoadRolesAndPrivileges()
        {
            // 1) Get only developer-created roles (solutionid = Guid.Empty)
            var roles = RetrieveAll("role", new ColumnSet("roleid", "name", "solutionid"))
                .Where(r => r.GetAttributeValue<Guid>("solutionid") == Guid.Empty)
                .ToList();

            // 2) Get privileges with objecttypecode
            var privilegesAll = RetrieveAll("privilege", new ColumnSet("privilegeid", "name", "objecttypecode"));

            // 3) Get custom entities (with caching)
            if (_customEntitiesCache == null)
            {
                var metaReq = new RetrieveAllEntitiesRequest
                {
                    EntityFilters = EntityFilters.Entity,
                    RetrieveAsIfPublished = true
                };
                var metaResp = (RetrieveAllEntitiesResponse)_service.Execute(metaReq);

                _customEntitiesCache = metaResp.EntityMetadata
                    .Where(e => e.IsCustomEntity == true && e.ObjectTypeCode.HasValue)
                    .ToDictionary(e => e.ObjectTypeCode.Value, e => e.LogicalName);
            }

            // 4) Filter privileges → keep only for custom entities
            var privilegeDict = privilegesAll
                .Where(p =>
                {
                    var otc = p.GetAttributeValue<int?>("objecttypecode");
                    return otc.HasValue && _customEntitiesCache.ContainsKey(otc.Value);
                })
                .ToDictionary(
                    p => p.Id,
                    p => p.GetAttributeValue<string>("name")
                );

            // 5) Get role-privileges mapping
            var allRolePrivileges = RetrieveAll("roleprivileges",
                new ColumnSet("roleid", "privilegedepthmask", "privilegeid"));

            var rolePrivilegeLookup = allRolePrivileges
                .GroupBy(rp => rp.GetAttributeValue<Guid>("roleid"))
                .ToDictionary(
                    g => g.Key,
                    g => g.ToList()
                );

            // 6) Build result matrix
            var data = new List<RolePrivilegeMatrix>();
            foreach (var role in roles)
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

                        if (!privilegeDict.ContainsKey(privilegeId))
                            continue; // ignore OOB privileges

                        string privilegeName = privilegeDict[privilegeId];
                        privilegesDict[privilegeName] = MapDepthMask(depthMask);
                    }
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

        /// <summary>
        /// Helper: Retrieve all records with paging support
        /// </summary>
        private List<Entity> RetrieveAll(string entityName, ColumnSet columnSet)
        {
            var result = new List<Entity>();
            var qe = new QueryExpression(entityName)
            {
                ColumnSet = columnSet,
                PageInfo = new PagingInfo
                {
                    Count = 100,
                    PageNumber = 1
                }
            };

            while (true)
            {
                var resp = _service.RetrieveMultiple(qe);
                result.AddRange(resp.Entities);

                if (!resp.MoreRecords)
                    break;

                qe.PageInfo.PageNumber++;
                qe.PageInfo.PagingCookie = resp.PagingCookie;
            }

            return result;
        }
    }
}
