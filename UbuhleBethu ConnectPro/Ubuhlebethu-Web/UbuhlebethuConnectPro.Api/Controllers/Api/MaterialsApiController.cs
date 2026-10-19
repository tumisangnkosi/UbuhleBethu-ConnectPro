using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UbuhlebethuConnectPro.Core.Models;
using UbuhlebethuConnectPro.WebApp.Data;

namespace UbuhlebethuConnectPro.Api.Controllers.Api
{
    public class MaterialSyncDto
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string ProjectId { get; set; } = string.Empty;
        public string MaterialName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public bool IsScanned { get; set; }
    }

    [ApiController]
    [IgnoreAntiforgeryToken]
    [Route("api/v1/materials")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class MaterialsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<MaterialsApiController> _logger;

        private static readonly ConcurrentDictionary<string, MaterialSyncDto> _materialsStore =
            new ConcurrentDictionary<string, MaterialSyncDto>();

        public MaterialsApiController(ApplicationDbContext db, ILogger<MaterialsApiController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult GetMaterials([FromQuery] string? projectId = null)
        {
            if (!string.IsNullOrEmpty(projectId))
            {
                var filtered = _materialsStore.Values
                    .Where(m => string.IsNullOrEmpty(m.ProjectId) || string.Equals(m.ProjectId, projectId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                return Ok(filtered);
            }
            return Ok(_materialsStore.Values.ToList());
        }

        [HttpPost("sync")]
        public async Task<IActionResult> SyncMaterials([FromBody] List<MaterialSyncDto> items)
        {
            if (items == null || items.Count == 0)
            {
                return Ok(new { success = true, count = 0, message = "No materials to sync" });
            }

            int syncedCount = 0;
            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    item.Id = Guid.NewGuid().ToString();
                }

                _materialsStore[item.Id] = item;
                syncedCount++;

                _logger.LogInformation("Material synced: {MaterialName} (Barcode: {Barcode}, ProjectId: {ProjectId}, Scanned: {IsScanned})",
                    item.MaterialName, item.Barcode, item.ProjectId, item.IsScanned);

                // If project ID is valid GUID, also persist or update MaterialTask in DbContext
                try
                {
                    if (Guid.TryParse(item.ProjectId, out var projectGuid))
                    {
                        var entityId = Guid.TryParse(item.Id, out var parsedId) ? parsedId : Guid.NewGuid();
                        var existing = await _db.MaterialTasks.FindAsync(entityId);
                        if (existing == null)
                        {
                            var newTask = new MaterialTask
                            {
                                Id = entityId,
                                ProjectId = projectGuid,
                                TaskName = item.MaterialName,
                                Quantity = item.Quantity,
                                Unit = "Units",
                                Completed = item.IsScanned,
                                DateRequired = DateTime.UtcNow
                            };
                            _db.MaterialTasks.Add(newTask);
                        }
                        else
                        {
                            existing.Quantity = item.Quantity;
                            existing.Completed = item.IsScanned;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to persist material {Id} to EF database", item.Id);
                }
            }

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to save material sync changes to database");
            }

            return Ok(new
            {
                success = true,
                count = syncedCount,
                syncedItems = items
            });
        }
    }
}
