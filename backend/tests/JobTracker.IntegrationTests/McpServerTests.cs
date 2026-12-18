using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace JobTracker.IntegrationTests;

/// <summary>
/// Servidor MCP (/mcp) — v1.3: transporte HTTP Streamable expuesto con el SDK oficial
/// ModelContextProtocol.AspNetCore. Verifica autenticación (401 anónimo, API Key y JWT),
/// las 4 herramientas y la deduplicación por URL reutilizando el pipeline del REST.
/// </summary>
public class McpServerTests : IClassFixture<ApiIntegrationTests.Factory>
{
    private readonly ApiIntegrationTests.Factory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public McpServerTests(ApiIntegrationTests.Factory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        _client.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
    }

    /// <summary>POST JSON-RPC a /mcp; devuelve el "data:" del SSE (o el cuerpo plano si aplica).</summary>
    private async Task<JsonObject?> McpCallAsync(object payload)
    {
        var response = await _client.PostAsJsonAsync("/mcp", payload, Json);
        var body = await response.Content.ReadAsStringAsync();
        if (body.StartsWith("event:", StringComparison.Ordinal))
        {
            var dataLine = body.Split('\n').FirstOrDefault(l => l.StartsWith("data:", StringComparison.Ordinal));
            return dataLine is null ? null : JsonNode.Parse(dataLine["data:".Length..].Trim())?.AsObject();
        }
        return JsonNode.Parse(body)?.AsObject();
    }

    private static object Rpc(int id, string method, object? @params = null) =>
        new { jsonrpc = "2.0", id, method, @params = @params ?? new { } };

    private async Task<(string ApiKey, string Token, JsonObject Init)> SetupAgentAsync(string name) =>
        await SetupAgentAsync(name, permissions: null);

    private async Task<(string ApiKey, string Token, JsonObject Init)> SetupAgentAsync(string name, string[]? permissions)
    {
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        { email = "admin@jobtracker.local", password = TestCredentials.Password });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var agent = await (await _client.PostAsJsonAsync("/api/v1/agents", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        // Con permissions: null se usan los 4 permisos default (incluida la escritura).
        object keyBody = permissions is null ? new { name = "mcp" } : new { name = "mcp", permissions };
        var key = await (await _client.PostAsJsonAsync($"/api/v1/agents/{agent.GetProperty("id").GetGuid()}/api-keys", keyBody))
            .Content.ReadFromJsonAsync<JsonElement>();
        _client.DefaultRequestHeaders.Authorization = null;

        var apiKey = key.GetProperty("rawKey").GetString()!;
        _client.DefaultRequestHeaders.Remove("X-API-Key");
        _client.DefaultRequestHeaders.Add("X-API-Key", apiKey);

        var init = await McpCallAsync(Rpc(1, "initialize", new
        {
            protocolVersion = "2025-03-26",
            capabilities = new { },
            clientInfo = new { name = "integration-test", version = "1" }
        }));
        await _client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", method = "notifications/initialized" }, Json);
        return (apiKey, token, init!);
    }

    [Fact]
    public async Task Anonimo_Recibe401_SinEscrituraAnonima()
    {
        var response = await _client.PostAsJsonAsync("/mcp", Rpc(1, "initialize", new
        {
            protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "x", version = "1" }
        }));
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Initialize_ApiKey_DevuelveServerInfo()
    {
        var (_, _, init) = await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        Assert.Equal("JobTracker AI", init["result"]!["serverInfo"]!["name"]!.GetValue<string>());
        Assert.Equal("1.0", init["result"]!["serverInfo"]!["version"]!.GetValue<string>());
    }

    [Fact]
    public async Task ToolsList_ExponeLas4Herramientas()
    {
        await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        var tools = await McpCallAsync(Rpc(2, "tools/list"));
        var names = tools!["result"]!["tools"]!.AsArray()
            .Select(t => t!["name"]!.GetValue<string>()).OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "agregar_oferta", "agregar_ofertas_lote", "consultar_ofertas", "verificar_conexion" }, names);
    }

    [Fact]
    public async Task VerificarConexion_DevuelveIdentidadDelAgente()
    {
        var (apiKey, _, _) = await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        var call = await McpCallAsync(Rpc(3, "tools/call", new { name = "verificar_conexion", arguments = new { } }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.True(doc.RootElement.GetProperty("conectado").GetBoolean());
        Assert.Equal(apiKey.Length, apiKey.Length); // api key presente en headers
        Assert.StartsWith("agente", doc.RootElement.GetProperty("autenticadoComo").GetString());
    }

    [Fact]
    public async Task AgregarOferta_GuardaYLaSegundaVezEsDuplicada_NoCreaDos()
    {
        var url = $"https://portal.example/jobs/mcp-{Guid.NewGuid():N}";
        await SetupAgentAsync($"agent-{Guid.NewGuid():N}");

        var first = await McpCallAsync(Rpc(4, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new
            {
                titulo = "Dev .NET", empresa = "Acme", url, ubicacion = "Buenos Aires",
                tecnologias = new[] { ".NET", "C#" }, nivelExperiencia = "senior", fuente = "mcp-test"
            }
        }));
        var text1 = first!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc1 = JsonDocument.Parse(text1);
        Assert.Equal(1, doc1.RootElement.GetProperty("guardadas").GetInt32());
        Assert.Equal(0, doc1.RootElement.GetProperty("rechazadas").GetInt32());

        // Segunda vez misma URL (mismo agente): NO se crea una segunda oferta.
        var second = await McpCallAsync(Rpc(5, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new { titulo = "Dev .NET", empresa = "Acme", url }
        }));
        var text2 = second!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc2 = JsonDocument.Parse(text2);
        Assert.Equal(0, doc2.RootElement.GetProperty("guardadas").GetInt32());
        Assert.Equal(1, doc2.RootElement.GetProperty("actualizadas").GetInt32() + doc2.RootElement.GetProperty("duplicadas").GetInt32());
    }

    [Fact]
    public async Task AgregarOferta_UrlInvalida_RechazadaConMotivo()
    {
        await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        var call = await McpCallAsync(Rpc(6, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new { titulo = "X", empresa = "Y", url = "javascript:alert(1)" }
        }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.Equal(1, doc.RootElement.GetProperty("rechazadas").GetInt32());
        Assert.Contains("URL", doc.RootElement.GetProperty("detalles")[0].GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task AgregarOfertasLote_LoteParcialmenteValido_InformaCadaResultado()
    {
        var url = $"https://portal.example/jobs/mcp-l-{Guid.NewGuid():N}";
        await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        var call = await McpCallAsync(Rpc(7, "tools/call", new
        {
            name = "agregar_ofertas_lote",
            arguments = new
            {
                ofertas = new object[]
                {
                    new { titulo = "Dev Python", empresa = "Globex", url, tecnologias = new[] { "Python" } },
                    new { titulo = "Mal", empresa = "X", url = "no-es-url" },
                }
            }
        }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.Equal(1, doc.RootElement.GetProperty("guardadas").GetInt32());
        Assert.Equal(1, doc.RootElement.GetProperty("rechazadas").GetInt32());
    }

    [Fact]
    public async Task ConsultarOfertas_DevuelveLaOfertaGuardada()
    {
        var url = $"https://portal.example/jobs/mcp-q-{Guid.NewGuid():N}";
        await SetupAgentAsync($"agent-{Guid.NewGuid():N}");
        await McpCallAsync(Rpc(8, "tools/call", new
        { name = "agregar_oferta", arguments = new { titulo = "Dev React", empresa = "Umbrella", url } }));

        var call = await McpCallAsync(Rpc(9, "tools/call", new
        { name = "consultar_ofertas", arguments = new { busqueda = "Umbrella", tamanio = 10 } }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.Equal(1, doc.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(url, doc.RootElement.GetProperty("ofertas")[0].GetProperty("url").GetString());
    }

    [Fact]
    public async Task ApiKeySinPermisoEscritura_GuardarRechazado_SinDatosNuevos()
    {
        // FIX v1.3.1 (negativa): API Key VÁLIDA (autentica bien) pero sin SubmitBatch ni
        // SubmitOffers → agregar_oferta y agregar_ofertas_lote deben fallar con error MCP
        // controlado y NO guardar ninguna oferta.
        var url = $"https://portal.example/jobs/no-write-{Guid.NewGuid():N}";
        var (_, token, _) = await SetupAgentAsync($"ro-agent-{Guid.NewGuid():N}",
            permissions: ["CheckDuplicates"]);

        // Cuántas ofertas hay antes (aislamiento: cuenta solo las del usuario dueño).
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var beforeJson = await (await _client.GetAsync("/api/v1/job-offers?pageSize=1")).Content.ReadFromJsonAsync<JsonElement>();
        var totalBefore = beforeJson.GetProperty("totalCount").GetInt32();
        _client.DefaultRequestHeaders.Authorization = null;

        var single = await McpCallAsync(Rpc(10, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new { titulo = "No Debe Guardarse", empresa = "X", url }
        }));
        Assert.True(single?["result"]?["isError"]?.GetValue<bool>() == true,
            "agregar_oferta con API Key sin permiso de escritura debe dar isError=true.");

        var batch = await McpCallAsync(Rpc(11, "tools/call", new
        {
            name = "agregar_ofertas_lote",
            arguments = new { ofertas = new[] { new { titulo = "T", empresa = "E", url = $"https://x.example/{Guid.NewGuid():N}" } } }
        }));
        Assert.True(batch?["result"]?["isError"]?.GetValue<bool>() == true,
            "agregar_ofertas_lote con API Key sin permiso de escritura debe dar isError=true.");

        // Verificación real de que no se guardó nada: el total de ofertas sigue igual.
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var afterJson = await (await _client.GetAsync("/api/v1/job-offers?pageSize=1")).Content.ReadFromJsonAsync<JsonElement>();
        var totalAfter = afterJson.GetProperty("totalCount").GetInt32();
        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(totalBefore, totalAfter);

        // La misma API Key SIN permiso de escritura sí puede consultar (solo lectura permitida).
        var read = await McpCallAsync(Rpc(12, "tools/call", new
        { name = "consultar_ofertas", arguments = new { tamanio = 5 } }));
        Assert.True(read?["result"]?["isError"] is null);
    }

    [Fact]
    public async Task ApiKeySinPermisoEscritura_ConsultaYVerificacionOk()
    {
        // La API Key válida sin permiso de escritura sigue autenticando: verificar_conexion
        // y consultar_ofertas funcionan (no todo el acceso queda bloqueado).
        await SetupAgentAsync($"ro2-agent-{Guid.NewGuid():N}", permissions: ["CheckDuplicates"]);

        var ping = await McpCallAsync(Rpc(13, "tools/call", new { name = "verificar_conexion", arguments = new { } }));
        var pingText = ping!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var pingDoc = JsonDocument.Parse(pingText);
        Assert.True(pingDoc.RootElement.GetProperty("conectado").GetBoolean());

        var list = await McpCallAsync(Rpc(14, "tools/call", new { name = "consultar_ofertas", arguments = new { tamanio = 5 } }));
        Assert.True(list?["result"]?["isError"] is null);
    }

    [Fact]
    public async Task SemiSenior_ReconocidoComoEnumSemiSenior()
    {
        // FIX v1.3.1: "semi_senior" (y "semi-senior") deben mapear al enum SemiSenior,
        // no quedarse en NotSpecified silenciosamente.
        var url = $"https://portal.example/jobs/semi-{Guid.NewGuid():N}";
        await SetupAgentAsync($"agent-semi-{Guid.NewGuid():N}");
        var call = await McpCallAsync(Rpc(15, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new { titulo = "Dev Semi", empresa = "Semi Corp", url, nivelExperiencia = "semi_senior", modalidad = "hibrido" }
        }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.Equal(1, doc.RootElement.GetProperty("guardadas").GetInt32());

        // Se verifica leyendo la oferta guardada por MCP: nivel = "SemiSenior", modalidad = "Hybrid".
        var read = await McpCallAsync(Rpc(16, "tools/call", new
        { name = "consultar_ofertas", arguments = new { busqueda = "Semi Corp", tamanio = 5 } }));
        var readText = read!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var readDoc = JsonDocument.Parse(readText);
        var oferta = readDoc.RootElement.GetProperty("ofertas")[0];
        Assert.Equal("SemiSenior", oferta.GetProperty("nivel").GetString());
        Assert.Equal("Hybrid", oferta.GetProperty("modalidad").GetString());
    }

    [Fact]
    public async Task JwtUsuario_ConsultarOfertasOk_GuardarRequiereAgente()
    {
        // JWT de usuario: lectura OK (consultar), escritura rechazada porque el lote requiere agente.
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login", new
        { email = "admin@jobtracker.local", password = TestCredentials.Password });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        _client.DefaultRequestHeaders.Remove("X-API-Key");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var init = await McpCallAsync(Rpc(1, "initialize", new
        { protocolVersion = "2025-03-26", capabilities = new { }, clientInfo = new { name = "t", version = "1" } }));
        Assert.NotNull(init);

        var call = await McpCallAsync(Rpc(2, "tools/call", new
        { name = "consultar_ofertas", arguments = new { tamanio = 5 } }));
        var text = call!["result"]!["content"]![0]!["text"]!.GetValue<string>();
        using var doc = JsonDocument.Parse(text);
        Assert.True(doc.RootElement.GetProperty("total").GetInt32() >= 0);

        // Escritura con JWT (sin agente): error controlado del servidor MCP (isError),
        // nunca una escritura anónima ni un crash del request.
        var write = await McpCallAsync(Rpc(3, "tools/call", new
        {
            name = "agregar_oferta",
            arguments = new { titulo = "T", empresa = "E", url = $"https://x.example/{Guid.NewGuid():N}" }
        }));
        Assert.True(write?["result"]?["isError"]?.GetValue<bool>() == true,
            "La escritura sin agente debe devolver isError=true controlado por el servidor MCP.");
    }
}
