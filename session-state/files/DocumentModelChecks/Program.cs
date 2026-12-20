using System.Text;
using System.Text.Json.Nodes;
using FlexibleHMI.DocumentModel;
using VariabeleManager;
using VariabeleManager.Interfaces;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
static async Task<HmiDocument> Load(string json) => await HmiDocument.LoadAsync(new MemoryStream(Encoding.UTF8.GetBytes(json)));
foreach (var file in new[] { "IMU3DPointViewer.hmi", "Penguin3DPointViewer.hmi" })
{
    var input = await File.ReadAllTextAsync(file);
    var document = await Load(input);
    Check(document.Items.Count > 0, $"{file}: root items");
    using var output = new MemoryStream();
    await document.WriteAsync(output);
    Check(JsonNode.DeepEquals(JsonNode.Parse(input), JsonNode.Parse(output.ToArray())), $"{file}: full JSON round trip");
}
var unknownJson = "{\"version\":1,\"items\":[{\"kind\":\"unknown\",\"name\":\"X\",\"children\":[],\"Data\":{\"future\":[1,2]}}],\"future\":true}";
var unknown = await Load(unknownJson);
Check(unknown.Items.Single().Kind == "unknown", "case-insensitive root and item properties");
using (var output = new MemoryStream()) { await unknown.WriteAsync(output); Check(JsonNode.DeepEquals(JsonNode.Parse(unknownJson), JsonNode.Parse(output.ToArray())), "unknown data preserved"); }
foreach (var json in new[] { "{}", "{\"Version\":\"1\",\"Items\":[]}", "{\"Version\":2,\"Items\":[]}", "{\"Version\":1,\"Items\":[{\"Kind\":\"x\"}]}" })
{
    try { await Load(json); throw new Exception("invalid document accepted: " + json); }
    catch (InvalidDataException) { }
}
var variables = new VariableHandler();
variables.Set("n", 3); variables.Set("b", true); variables.Set("s", "live");
variables.Set("struct", new StructValue("T", new Dictionary<string, object?> { ["number"] = 7.0 }));
var direct = new HmiValueSource("2", "");
Check(direct.ResolveNumber(variables, 0, 10).Value == 2, "direct number");
Check(new HmiValueSource("2", "n").ResolveNumber(variables, 0, 10).Value == 3, "integer binding");
Check(new HmiValueSource("2", "b").ResolveNumber(variables, 0, 10, true, true).Value == 1, "Boolean binding");
Check(new HmiValueSource("2", "struct.number").ResolveNumber(variables, 0, 10).Value == 7, "struct binding");
var fallback = new HmiValueSource("2", "missing").ResolveNumber(variables, 0, 10);
Check(fallback.Value == 2 && fallback.Status is not null, "missing binding reports fallback");
Check(new HmiValueSource("x", "s").ResolveString(variables).Value == "live", "string binding");
Check(new HmiValueSource("false", "b").ResolveBoolean(variables).Value, "Boolean source");
var invalidBoolean = new HmiValueSource("false", "n").ResolveBoolean(variables);
Check(!invalidBoolean.Value && invalidBoolean.Status is not null, "Boolean fallback");
variables.Set("choice", "  VERTICAL  ");
Check(new HmiValueSource("Horizontal", "choice").ResolveChoice(variables, ["Horizontal", "Vertical"]).Value == "Vertical", "case-insensitive choice");
var invalidChoice = new HmiValueSource("Horizontal", "s").ResolveChoice(variables, ["Horizontal", "Vertical"]);
Check(invalidChoice.Value == "Horizontal" && invalidChoice.Status is not null, "choice fallback");
ButtonsPortableChecks.Run();
FlightInstrumentPortableChecks.Run();
DocumentVariablesPortableChecks.Run();
CellGridPortableChecks.Run();
ManualCommunicationPortableChecks.Run();
MqttRuntimeChecks.Run();
PointViewerPortableChecks.Run();
VuMeterPortableChecks.Run();
var sample = await Load(await File.ReadAllTextAsync("IMU3DPointViewer.hmi"));
static IEnumerable<HmiItem> Flatten(IEnumerable<HmiItem> items) => items.SelectMany(item => new[] { item }.Concat(Flatten(item.Children)));
var instruments = Flatten(sample.Items).Where(item => FlightInstrumentModel.Supports(item.Kind)).ToArray();
Check(instruments.Length == 3, "sample contains all three flight instruments");
foreach (var instrument in instruments)
{
    var snapshot = FlightInstrumentModel.Load(instrument.Kind, instrument.Raw.GetProperty("Data"), variables).Read();
    Check(snapshot.Values.Count > 0, $"sample {instrument.Kind} loaded");
}
Console.WriteLine("Document, binding, Buttons, and flight instrument checks passed.");
