using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SintLeoPannenkoeken.Blazor.Client.Auth;
using SintLeoPannenkoeken.Blazor.Client.Server;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

namespace SintLeoPannenkoeken.Blazor.Controllers
{
    [Route("api/[controller]")]
    [Authorize(Roles = $"{Roles.RolesForBestellingen}")]
    [ApiController]
    public class BestellingenController : ControllerBase
    {
        private readonly ILogger<BestellingenController> _logger;
        private readonly IServerData _serverData;

        public BestellingenController(ILogger<BestellingenController> logger, IServerData serverData)
        {
            _logger = logger;
            _serverData = serverData;
        }

        [HttpGet]
        [Route("{scoutsjaar:int}")]
        public async Task<IActionResult> Get(int scoutsjaar)
        {
            var bestellingeDtos = await _serverData.GetBestellingen(scoutsjaar);
            return Ok(bestellingeDtos);
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] NewBestellingDto bestellingDto)
        {
            var result = await _serverData.CreateBestelling(bestellingDto);
            return Ok(result);
        }

        [HttpPut]
        public async Task<IActionResult> Put([FromBody] UpdateBestellingDto bestellingDto)
        {
            await _serverData.UpdateBestelling(bestellingDto);
            return NoContent();
        }

        [HttpDelete]
        [Route("{bestellingId:int}")]
        public async Task<IActionResult> Delete(int bestellingId)
        {
            await _serverData.DeleteBestelling(bestellingId);
            return Ok();
        }

        [HttpPut]
        [Route("{bestellingId:int}/delivery")]
        public async Task<IActionResult> Delivery(int bestellingId, [FromBody] BestellingGeleverdDto dto)
        {
            await _serverData.UpdateGeleverd(bestellingId, dto.Geleverd);

            return NoContent();
        }

        [HttpPut]
        [Route("{bestellingId:int}/betaald")]
        public async Task<IActionResult> Betaald(int bestellingId, [FromBody] BestellingBetaaldDto dto)
        {
            await _serverData.UpdateBetaald(bestellingId, dto.Betaald);

            return NoContent();
        }

        [HttpGet()]
        [Route("{scoutsjaar:int}/importdata")]
        public async Task<IActionResult> ImportData(int scoutsjaar)
        {
            var result = await _serverData.ImportOnlineBestellingen(scoutsjaar);
            return Ok(result);
        }

        [HttpPut]
        [Route("{scoutsjaar:int}/savehangendebestelling/{hangendeBestellingId:int}")]
        public async Task<IActionResult> SaveHangendeBestelling(int scoutsjaar, int hangendeBestellingId, [FromBody] dynamic data)
        {
            int straatId = (int)data.straatId;
            int lidId = (int)data.lidId;
            
            await _serverData.SaveHangendeBestelling(hangendeBestellingId, straatId, lidId, scoutsjaar);
            return Ok();
        }
    }
}
