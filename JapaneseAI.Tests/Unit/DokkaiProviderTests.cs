using System.Net;
using System.Text.Json;
using JapaneseAI.Api.Dokkai;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Services;
using Microsoft.Extensions.Configuration;
namespace JapaneseAI.Tests.Unit;
public class DokkaiProviderTests {
 private sealed class Handler(string finish):HttpMessageHandler {
 public JsonElement Body;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Body=JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));var text=JsonSerializer.Serialize(DokkaiQualityTests.Content(5,"short",80),new JsonSerializerOptions(JsonSerializerDefaults.Web));return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{candidates=new[]{new{finishReason=finish,content=new{parts=new[]{new{text}}}}},usageMetadata=new{promptTokenCount=12,candidatesTokenCount=34}}))};}
 }
 private sealed class Factory(HttpMessageHandler handler):IHttpClientFactory {public HttpClient CreateClient(string name)=>new(handler,false);}
 private static GeminiDokkaiProvider Provider(Handler handler)=>new(new Factory(handler),new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"DokkaiAi:ApiKey","fixture-not-real"}}).Build());
 [Theory][InlineData(5)][InlineData(4)][InlineData(3)][InlineData(2)][InlineData(1)]public async Task SendsLevelRubricInSystemInstructionAndDataSeparately(int level){using var handler=new Handler("STOP");var input=new LlmDokkaiRequest(level,"short","CUSTOM_DATA_ONLY",1,DokkaiPolicy.Length(level,"short"),["REFERENCE_DATA_ONLY"]);var result=await Provider(handler).Generate("gemini-3.5-flash-lite",input,default);var body=handler.Body;var system=body.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;Assert.Contains($"N{level}:",system);Assert.Contains("PURPOSEFUL DISTRACTORS",system);Assert.DoesNotContain("CUSTOM_DATA_ONLY",system);var data=body.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;Assert.Contains("CUSTOM_DATA_ONLY",data);Assert.Contains("REFERENCE_DATA_ONLY",data);Assert.Equal(0.4,body.GetProperty("generationConfig").GetProperty("temperature").GetDouble());Assert.Equal(12000,body.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());Assert.Equal(12,result.InputTokens);}
 [Theory][InlineData("MAX_TOKENS")][InlineData("SAFETY")][InlineData("")]public async Task NonStopResponseIsRejected(string finish){using var handler=new Handler(finish);await Assert.ThrowsAsync<DokkaiProviderException>(()=>Provider(handler).Generate("gemini-3.5-flash-lite",new(5,"short","School",1,80,[]),default));}
}
