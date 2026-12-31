using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Data;

namespace ViviliamApi.Controllers
{
    [Route("")]
    [ApiController]
    public class NotificationsController : ControllerBase
    {
        private readonly IWebHostEnvironment Environment;

        public NotificationsController(IWebHostEnvironment environment)
        {
            Environment = environment;
        }

        [Route("api/audios")]
        [HttpGet]
        public IActionResult audios()
        {
            try
            {
                DataTable dtTemp = new DataTable();
                dtTemp = ReadAudios("audios.xml");

                string json = JsonConvert.SerializeObject(dtTemp, Formatting.Indented);
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                return StatusCode(500, "An error occurred: " + ex.Message);
            }
        }

        [Route("api/audio")]
        [HttpGet]
        public IActionResult audio(string? date = null, string? type = null)
        {
            try
            {
                DataTable dtTemp = ReadAudio("audio.xml");

                // Filter by date and type
                IEnumerable<DataRow> filteredRows = dtTemp.AsEnumerable();

                if (!string.IsNullOrEmpty(date) && dtTemp.Columns.Contains("date"))
                {
                    filteredRows = filteredRows.Where(row => row.Field<string>("date") == date);
                }

                if (!string.IsNullOrEmpty(type) && dtTemp.Columns.Contains("type"))
                {
                    filteredRows = filteredRows.Where(row =>
                        string.Equals(row.Field<string>("type"), type, StringComparison.OrdinalIgnoreCase));
                }

                var audioList = filteredRows.Select(row => new
                {
                    type = row.Field<string>("type"),
                    date = row.Field<string>("date"),
                    url = row.Field<string>("url"),
                    duration = int.TryParse(row.Field<string>("duration"), out int d) ? d : 0,
                    formattedDuration = FormatDuration(int.TryParse(row.Field<string>("duration"), out int d2) ? d2 : 0)
                }).ToList();

                if (!string.IsNullOrEmpty(date) && audioList.Count == 0)
                {
                    var message = !string.IsNullOrEmpty(type)
                        ? $"No {type} audio found for {date}"
                        : $"No audio found for {date}";
                    return NotFound(new { error = message });
                }

                var response = new
                {
                    date = date,
                    count = audioList.Count,
                    audio = audioList
                };

                return new JsonResult(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "An error occurred: " + ex.Message });
            }
        }

        [Route("api/audio/types")]
        [HttpGet]
        public IActionResult audioTypes()
        {
            try
            {
                DataTable dtTemp = ReadAudio("audio.xml");
                var types = dtTemp.AsEnumerable()
                    .Select(row => row.Field<string>("type"))
                    .Where(t => !string.IsNullOrEmpty(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(t => t)
                    .ToList();

                return new JsonResult(new { types });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "An error occurred: " + ex.Message });
            }
        }

        [Route("api/notifications")]
        [HttpGet]
        public IActionResult notifications()
        {
            try
            {
                DataTable dtTemp = new DataTable();
                dtTemp = ReadNotifications("notifications.xml");
                string json = JsonConvert.SerializeObject(dtTemp, Formatting.Indented);
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                return StatusCode(500, "An error occurred: " + ex.Message);
            }
        }

        [Route("api/events")]
        [HttpGet]
        public IActionResult events()
        {
            DataTable dtTemp = new DataTable();
            dtTemp = ReadEvents("events.xml");
            string json = JsonConvert.SerializeObject(dtTemp, Formatting.Indented);
            return Content(json, "application/json");
        }

        [Route("api/misc")]
        [HttpGet]
        public IActionResult misc()
        {
            try
            {
                DataTable dtTemp = new DataTable();
                dtTemp = ReadMisc("misc.xml");
                string json = JsonConvert.SerializeObject(dtTemp, Formatting.Indented);
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                return StatusCode(500, "An error occurred: " + ex.Message);
            }
        }

        [NonAction]
        public DataTable ReadEvents(string file)
        {
            DataTable table = new DataTable("Events");
            var filePath = Path.Combine(this.Environment.ContentRootPath, @"Notifications/" + file);
            DataSet lstNode = new DataSet();
            lstNode.ReadXml(filePath);
            table = lstNode.Tables["Events"]!;
            return table;
        }

        [NonAction]
        public DataTable ReadNotifications(string file)
        {
            DataTable table = new DataTable("Notifications");
            var filePath = Path.Combine(this.Environment.ContentRootPath, @"Notifications/" + file);
            DataSet lstNode = new DataSet();
            lstNode.ReadXml(filePath);
            table = lstNode.Tables["Notifications"]!;
            return table;
        }

        [NonAction]
        public DataTable ReadAudios(string file)
        {
            DataTable table = new DataTable("Audios");
            var filePath = Path.Combine(this.Environment.ContentRootPath, @"Notifications/" + file);
            DataSet lstNode = new DataSet();
            lstNode.ReadXml(filePath);
            table = lstNode.Tables["Audios"]!;
            return table;
        }

        [NonAction]
        public DataTable ReadAudio(string file)
        {
            DataTable table = new DataTable("Audio");
            var filePath = Path.Combine(this.Environment.ContentRootPath, @"Notifications/" + file);
            DataSet lstNode = new DataSet();
            lstNode.ReadXml(filePath);
            table = lstNode.Tables["Audio"]!;
            return table;
        }

        [NonAction]
        public DataTable ReadMisc(string file)
        {
            DataTable table = new DataTable("Misc");
            var filePath = Path.Combine(this.Environment.ContentRootPath, @"Notifications/" + file);
            DataSet lstNode = new DataSet();
            lstNode.ReadXml(filePath);
            table = lstNode.Tables["Misc"]!;
            return table;
        }

        [NonAction]
        private string FormatDuration(int seconds)
        {
            int mins = seconds / 60;
            int secs = seconds % 60;
            return $"{mins}:{secs.ToString("D2")}";
        }
    }
}
