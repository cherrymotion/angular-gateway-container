using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using CoherentGateway.Gateway.Services;

namespace CoherentGateway.Gateway.Controllers
{
    [ApiController]
    [Route("api/laser")]
    public class LaserController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public LaserController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet("values")]
        public async Task<IActionResult> GetValues(CancellationToken ct)
        {
            var host = _configuration["Machine:Host"] ?? "127.0.0.1";
            var port = int.TryParse(_configuration["Machine:Port"], out var parsedPort) ? parsedPort : 4000;

            try
            {
                var pulseEnergy = await TclClient.SendCommandAsync(host, port, "GET PulseEnergy", ct);
                var voltage = await TclClient.SendCommandAsync(host, port, "GET Voltage", ct);
                var temperature = await TclClient.SendCommandAsync(host, port, "GET Temperature", ct);

                return Ok(new
                {
                    PulseEnergy = float.Parse(pulseEnergy.Split(' ')[1]),
                    Voltage = float.Parse(voltage.Split(' ')[1]),
                    Temperature = float.Parse(temperature.Split(' ')[1])
                });
            }
            catch (TclCommunicationException ex)
            {
                return StatusCode(502, new { error = ex.Message });
            }
        }

        [HttpPost("pulse-energy")]
        public async Task<IActionResult> SetPulseEnergy([FromBody] SetValueRequest request, CancellationToken ct)
        {
            return await SetParameter("SET PulseEnergy", request.Value, ct);
        }

        [HttpPost("voltage")]
        public async Task<IActionResult> SetVoltage([FromBody] SetValueRequest request, CancellationToken ct)
        {
            return await SetParameter("SET Voltage", request.Value, ct);
        }

        [HttpPost("temperature")]
        public async Task<IActionResult> SetTemperature([FromBody] SetValueRequest request, CancellationToken ct)
        {
            return await SetParameter("SET Temperature", request.Value, ct);
        }

        private async Task<IActionResult> SetParameter(string commandPrefix, float value, CancellationToken ct)
        {
            var host = _configuration["Machine:Host"] ?? "127.0.0.1";
            var port = int.TryParse(_configuration["Machine:Port"], out var parsedPort) ? parsedPort : 4000;

            try
            {
                var response = await TclClient.SendCommandAsync(host, port, $"{commandPrefix} {value}", ct);
                return Ok(new { response });
            }
            catch (TclCommunicationException ex)
            {
                return StatusCode(502, new { error = ex.Message });
            }
        }
    }

    public class SetValueRequest
    {
        public float Value { get; set; }
    }
}