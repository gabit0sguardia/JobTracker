using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JobTracker.Application.DTOs;
using Xunit;
using Microsoft.AspNetCore.Hosting;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Ítems 6 y 5: el estado informado por el agente se preserva y la validación de URLs
/// rechaza esquemas peligrosos y datos fuera de rango en todos los mecanismos de ingreso.
/// </summary>
public class ExecutionAndValidationTests : IClassFixture<ApiIntegrationTests.Factory>
{
    private readonly ApiIntegrationTests.Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    public ExecutionAndValidationTests(ApiIntegrationTests.Factory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "admin@jobtracker.local",
            password = "Integration-Test-2026!"
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<(Guid AgentId, string RawKey)> CreateAgentWithKeyAsync(string token, string name)
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var createAgent = await _client.PostAsJsonAsync("/api/v1/agents", new { name, provider = "P" });
        var agent = await createAgent.Content.ReadFromJsonAsync<JsonElement>(Json);
        var agentId = agent.GetProperty("id").GetGuid();
        var createKey = await _client.PostAsJsonAsync($"/api/v1/agents/{agentId}/api-keys", new { name = "k" });
        var keyBody = await createKey.Content.ReadFromJsonAsync<JsonElement>(Json);
        return (agentId, keyBody.GetProperty("rawKey").GetString()!);
    }

    private static JobOfferSubmissionDto ValidOffer(string id, Action<JobOfferSubmissionDto>? mutate = null)
    {
        var offer = new JobOfferSubmissionDto
        {
            ExternalId = id, Title = "Dev", Company = "Acme", Portal = "P",
            OriginalUrl = $"https://portal.example/job/{id}"
        };
        mutate?.Invoke(offer);
        return offer;
    }

    private async Task<BatchResponseDto> SendBatch(string key, BatchRequestDto batch)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/job-offers/batch")
        { Content = JsonContent.Create(batch) };
        request.Headers.Add("X-API-Key", key);
        var response = await _client.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<BatchResponseDto>(Json)!;
    }

    // ---------- Ítem 6: estado de ejecución ----------

    [Fact]
    public async Task BusquedaInformadaComoFailedSinOfertas_SeConservaComoFailed()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "FailedSearch");

        var result = await SendBatch(key, new BatchRequestDto
        {
            ExternalExecutionId = "failed-exec-1",
            ExecutionStatus = "Failed",
            OffersFound = 0,
            Offers = [], // búsqueda fallida sin resultados
        });
        Assert.True(result.Success);
        Assert.Equal(0, result.Created);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var executions = await _client.GetAsync("/api/v1/search-executions?page=1&pageSize=50");
        var page = await executions.Content.ReadFromJsonAsync<JsonElement>(Json);
        var execution = page.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("agentName").GetString() == "FailedSearch");
        Assert.Equal("failed", execution.GetProperty("status").GetString());

        // LastSuccessfulExecutionAt NO se actualiza para búsquedas fallidas.
        var agents = await _client.GetFromJsonAsync<JsonElement>("/api/v1/agents", Json);
        var agent = agents.EnumerateArray().First(a => a.GetProperty("name").GetString() == "FailedSearch");
        Assert.True(agent.GetProperty("lastSuccessfulExecutionAt").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined);
        Assert.True(agent.GetProperty("lastExecutionAt").ValueKind is JsonValueKind.String);
    }

    [Fact]
    public async Task BusquedaParcialConItemsRechazados_ConservaPartiallyCompleted()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "PartialStatus");

        var result = await SendBatch(key, new BatchRequestDto
        {
            ExecutionStatus = "PartiallyCompleted",
            Offers = [ValidOffer("partial-status-1"), ValidOffer("invalid-item", o => { o.ExternalId = null; o.Title = ""; })]
        });
        Assert.Equal(1, result.Created);
        Assert.Equal(1, result.Rejected);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var executions = await _client.GetAsync("/api/v1/search-executions?page=1&pageSize=50");
        var page = await executions.Content.ReadFromJsonAsync<JsonElement>(Json);
        var execution = page.GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("agentName").GetString() == "PartialStatus");
        Assert.Equal("partiallyCompleted", execution.GetProperty("status").GetString());
    }

    [Fact]
    public async Task RegistroYActualizacionDeEjecuciones_PreservanEstadoDelAgente()
    {
        var token = await LoginAsync();
        var (_, key) = await CreateAgentWithKeyAsync(token, "ExecRegister");

        var register = new HttpRequestMessage(HttpMethod.Post, "/api/v1/search-executions")
        {
            Content = JsonContent.Create(new ExecutionRegisterDto { ExternalExecutionId = "e-1", ExecutionStatus = "Running" })
        };
        register.Headers.Add("X-API-Key", key);
        var response = await _client.SendAsync(register);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        var executionId = body.GetProperty("executionId").GetGuid();

        var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/search-executions/{executionId}")
        {
            Content = JsonContent.Create(new ExecutionRegisterDto { ExecutionStatus = "Failed", FinishedAt = DateTime.UtcNow, Errors = ["timeout del portal"] })
        };
        patch.Headers.Add("X-API-Key", key);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(patch)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/search-executions/{executionId}", Json);
        Assert.Equal("failed", detail.GetProperty("status").GetString());
        Assert.Contains("timeout", detail.GetProperty("errors")[0].GetString(), StringComparison.Ordinal);
    }

    // ---------- Ítem 5: validación de URLs y rangos ----------

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    [InlineData("file:///etc/passwd")]
    [InlineData("vbscript:msgbox")]
    [InlineData("/relative/path")]
    [InlineData("no-es-url")]
    public async Task EsquemasPeligrososYUrlsInvalidas_SonRechazados(string url)
    {
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var offer = ValidOffer("bad-url", o => o.OriginalUrl = url);
        var response = await _client.PostAsJsonAsync("/api/v1/job-offers", offer);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ApplicationUrlInvalida_SiendoOriginalValida_TambienEsRechazada()
    {
        // Caso exacto del bug original: la condición AND incorrecta dejaba pasar applicationUrl inválida.
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var offer = ValidOffer("app-url-bug", o => o.ApplicationUrl = "javascript:alert(document.cookie)");
        var response = await _client.PostAsJsonAsync("/api/v1/job-offers", offer);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SalarioMaximoMenorAlMinimo_YLimitesDeLongitud_SonRechazados()
    {
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var badSalary = ValidOffer("bad-salary", o => { o.SalaryMinimum = 2000; o.SalaryMaximum = 1000; });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/v1/job-offers", badSalary)).StatusCode);

        var longTitle = ValidOffer("long-title", o => o.Title = new string('x', 301));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/v1/job-offers", longTitle)).StatusCode);

        var badCompatibility = ValidOffer("bad-compat", o => o.CompatibilityScore = 150);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/v1/job-offers", badCompatibility)).StatusCode);

        var badDate = ValidOffer("bad-date", o => o.PublishedAt = new DateTime(1980, 1, 1));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/v1/job-offers", badDate)).StatusCode);
    }

    [Fact]
    public async Task EdicionManualAplicaLasMismasValidaciones()
    {
        var token = await LoginAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var create = await _client.PostAsJsonAsync("/api/v1/job-offers", ValidOffer("manual-edit"));
        create.EnsureSuccessStatusCode();
        var dto = await create.Content.ReadFromJsonAsync<JsonElement>(Json);
        var offerId = dto.GetProperty("id").GetGuid();

        var badUpdate = ValidOffer("manual-edit", o => o.ApplicationUrl = "data:text/html,<script>alert(1)</script>");
        var response = await _client.PutAsJsonAsync($"/api/v1/job-offers/{offerId}", badUpdate);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // También en el mecanismo masivo de agentes.
        var (_, key) = await CreateAgentWithKeyAsync(token, "BatchValidation");
        var result = await SendBatch(key, new BatchRequestDto
        {
            Offers = [ValidOffer("batch-bad-url", o => o.OriginalUrl = "javascript:alert(1)")]
        });
        Assert.Equal(1, result.Rejected);
        Assert.Equal(0, result.Created);
    }
}
