using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SintLeoPannenkoeken.Blazor.Client.Auth;
using SintLeoPannenkoeken.Blazor.Client.Server;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

namespace SintLeoPannenkoeken.Blazor.Controllers
{
    [Route("api/[controller]")]
    [Authorize(Roles = Roles.RolesForInstellingen)]
    [ApiController]
    public class InstellingenController : ControllerBase
    {
        private readonly ILogger<InstellingenController> _logger;
        private readonly IServerData _serverData;

        public InstellingenController(ILogger<InstellingenController> logger, IServerData serverData)
        {
            _logger = logger;
            _serverData = serverData;
        }

        [HttpGet]
        [Route("")]
        public async Task<IActionResult> Get()
        {
            var instellingen = await _serverData.GetInstellingen();
            return Ok(instellingen);
        }

        [HttpPost]
        public async Task<IActionResult> UpdateInstelling([FromBody] InstellingDto instellingDto)
        {
            await _serverData.UpdateInstelling(instellingDto);
            return Ok();
        }
    }
}
