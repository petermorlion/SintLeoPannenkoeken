using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SintLeoPannenkoeken.Blazor.Client.Auth;
using SintLeoPannenkoeken.Blazor.Client.Server;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;
using Microsoft.AspNetCore.Components.Forms;

namespace SintLeoPannenkoeken.Blazor.Controllers
{
    [Route("api/[controller]")]
    [Authorize(Roles = $"{Roles.RolesForLeden}")]
    [ApiController]
    public class LedenController : ControllerBase
    {
        private readonly ILogger<LedenController> _logger;
        private readonly IServerData _serverData;

        public LedenController(ILogger<LedenController> logger, IServerData serverData)
        {
            _logger = logger;
            _serverData = serverData;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var lidDtos = await _serverData.GetLeden();
            return Ok(lidDtos);
        }

        [HttpPost]
        public async Task<IActionResult> CreateLid([FromBody] NewLidDto lidDto)
        {
            var result = await _serverData.CreateLid(lidDto);
            return Ok(result);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateLid([FromBody] LidDto lidDto)
        {
            await _serverData.UpdateLid(lidDto);
            return Ok();
        }

        [HttpPost("import")]
        public async Task<IActionResult> ImportLeden(IFormFile file)
        {
            using (var stream = file.OpenReadStream())
            {
                var results = await _serverData.ImportLeden(stream, file.FileName);
                return Ok(results);
            }
        }
    }
}
