// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Providers;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>The masking client: what it sends, what it gives back, what it refuses and that it hands on every other member.</summary>
[TestFixture]
public class MaskingLlmProviderTests
{
    private const string Mail = "anna.muster@example.net";

    private ILLMProvider _inner = null!;
    private LLMProviderRequest? _sent;
    private LLMProviderResponse _answer = null!;

    [SetUp]
    public void SetUp()
    {
        _sent = null;
        _answer = new LLMProviderResponse();
        _inner = Substitute.For<ILLMProvider>();
        _inner.ProcessAsync(Arg.Do<LLMProviderRequest>(request => _sent = request), Arg.Any<CancellationToken>()).Returns(_ => _answer);
    }

    [Test]
    public async Task Every_text_of_the_request_is_masked_and_the_request_of_the_caller_stays_as_it_is()
    {
        var request = Request();
        var before = JsonSerializer.Serialize(request);

        await Masking().ProcessAsync(request);

        JsonSerializer.Serialize(request).ShouldBe(before);
        var sent = _sent.ShouldNotBeNull();
        foreach (var text in new[]
        {
            sent.Message, sent.SystemPrompt, sent.VolatileSystemPrompt, sent.ConversationHistory[0].Content, sent.AvailableFunctions[0].Description,
        })
        {
            text.ShouldNotBeNull();
            text.ShouldContain("XNAME-0001");
            text.ShouldContain("XMAIL-0001");
            text.ShouldNotContain("Anna");
            text.ShouldNotContain(Mail);
        }
    }

    [Test]
    public async Task Everything_else_of_the_request_is_handed_on()
    {
        string[] masked =
        [
            nameof(LLMProviderRequest.Message), nameof(LLMProviderRequest.SystemPrompt), nameof(LLMProviderRequest.VolatileSystemPrompt),
            nameof(LLMProviderRequest.ConversationHistory), nameof(LLMProviderRequest.AvailableFunctions), nameof(LLMProviderRequest.ImagePng),
        ];
        var others = typeof(LLMProviderRequest).GetProperties().Where(property => property.CanWrite && !masked.Contains(property.Name)).ToList();
        var request = Request();
        foreach (var property in others)
        {
            property.SetValue(request, Filled(property.PropertyType));
        }

        await Masking().ProcessAsync(request);

        foreach (var property in others)
        {
            property.GetValue(_sent).ShouldBe(property.GetValue(request), property.Name);
        }

        typeof(LLMFunction).GetProperties().Select(property => property.Name).Order().ShouldBe(
            [nameof(LLMFunction.Description), nameof(LLMFunction.Name), nameof(LLMFunction.Parameters), nameof(LLMFunction.RequiredParameters)]);
        typeof(LLMMessage).GetProperties().Select(property => property.Name).Order().ShouldBe(
            [nameof(LLMMessage.Content), nameof(LLMMessage.Role), nameof(LLMMessage.Timestamp)]);
        var tool = _sent!.AvailableFunctions[0];
        tool.Name.ShouldBe("send");
        tool.Parameters.ShouldBe(request.AvailableFunctions[0].Parameters);
        tool.RequiredParameters.ShouldBe(["to"]);
        _sent.ConversationHistory[0].Role.ShouldBe("user");
        _sent.ConversationHistory[0].Timestamp.ShouldBe(DateTime.UnixEpoch);
    }

    [Test]
    public async Task The_texts_of_a_parameter_schema_are_masked_and_its_structure_and_the_schema_of_the_caller_stay()
    {
        const string Schema =
            """
            {"type":"object","title":"Anna","description":"For Anna","format":"Anna","pattern":"Anna","required":["Anna"],
             "default":{"Anna":"Anna"},"examples":["Anna",5],"$comment":"Anna",
             "properties":{"Anna":{"type":"string","enum":["Anna","other"],"enumNames":["Anna"],"x-enumDescriptions":{"Anna":"Anna"}},"title":{"type":"string","const":"Anna"}},
             "items":{"anyOf":[{"description":"Anna","minLength":2}]}}
            """;
        const string Expected =
            """
            {"type":"object","title":"XNAME-0001","description":"For XNAME-0001","format":"Anna","pattern":"Anna","required":["Anna"],
             "default":{"Anna":"XNAME-0001"},"examples":["XNAME-0001",5],"$comment":"XNAME-0001",
             "properties":{"Anna":{"type":"string","enum":["XNAME-0001","other"],"enumNames":["XNAME-0001"],"x-enumDescriptions":{"Anna":"XNAME-0001"}},"title":{"type":"string","const":"XNAME-0001"}},
             "items":{"anyOf":[{"description":"XNAME-0001","minLength":2}]}}
            """;
        var request = Request();
        var untouched = JsonSerializer.Deserialize<JsonElement>("""{"type":"string"}""");
        request.AvailableFunctions[0].Parameters = new()
        {
            ["Anna"] = JsonSerializer.Deserialize<JsonElement>(Schema),
            ["built"] = new Dictionary<string, object> { ["type"] = "string", ["enum"] = new List<string> { "Anna" } },
            ["plain"] = untouched,
        };
        var before = JsonSerializer.Serialize(request);

        await Masking().ProcessAsync(request);

        JsonSerializer.Serialize(request).ShouldBe(before);
        var sent = _sent!.AvailableFunctions[0].Parameters;
        sent.Keys.ShouldBe(["Anna", "built", "plain"]);
        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(sent["Anna"]), JsonNode.Parse(Expected)).ShouldBeTrue(JsonSerializer.Serialize(sent["Anna"]));
        JsonSerializer.Serialize(sent["built"]).ShouldBe("""{"type":"string","enum":["XNAME-0001"]}""");
        sent["plain"].ShouldBe(untouched);
    }

    [TestCase("Anna")]
    [TestCase("ANNA – privat")]
    [TestCase("Termine \"Anna\" \\ 2026")]
    [TestCase("anna.muster@example.net")]
    [TestCase("XNAME-0001")]
    public async Task A_masked_choice_comes_back_in_the_arguments_exactly_as_the_tool_offered_it(string choice)
    {
        var request = Request();
        request.AvailableFunctions[0].Parameters = new()
        {
            ["calendar"] = JsonSerializer.SerializeToElement(new Dictionary<string, object> { ["type"] = "string", ["enum"] = new[] { choice } }),
        };
        _inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var offered = ((JsonElement)call.Arg<LLMProviderRequest>().AvailableFunctions[0].Parameters["calendar"]).GetProperty("enum")[0];
            offered.GetString().ShouldNotBe(choice);
            return new LLMProviderResponse { FunctionCalls = [new LLMFunctionCall { Parameters = new() { ["calendar"] = offered.Clone() } }] };
        });

        var response = await Masking().ProcessAsync(request);

        var answered = response.FunctionCalls.ShouldHaveSingleItem();
        ((JsonElement)answered.Parameters["calendar"]).GetString().ShouldBe(choice);
        answered.IsRejectedUnknownPseudonym.ShouldBeFalse();
    }

    [Test]
    public async Task The_codes_are_explained_only_when_one_was_written()
    {
        await Masking().ProcessAsync(new LLMProviderRequest { SystemPrompt = "Be brief.", Message = "Hello" });
        _sent!.SystemPrompt.ShouldBe("Be brief.");

        await Masking().ProcessAsync(new LLMProviderRequest { SystemPrompt = "Be brief.", Message = "Anna" });
        _sent!.SystemPrompt.ShouldStartWith("Be brief.");
        _sent.SystemPrompt.ShouldContain(LlmMaskDefaults.Explanation);
    }

    [Test]
    public async Task The_answer_and_the_arguments_of_a_tool_call_come_back_with_their_values()
    {
        _answer.Content = "Gruss an XNAME-0001";
        _answer.FunctionCalls.Add(new LLMFunctionCall
        {
            FunctionName = "send",
            Parameters = new()
            {
                ["plain"] = "XNAME-0001",
                ["count"] = 3,
                ["nested"] = JsonSerializer.Deserialize<JsonElement>("""{"to":["XMAIL-0001"],"text":"Hallo\nXNAME\u20110001","n":5}"""),
            },
        });

        var response = await Masking().ProcessAsync(Request());

        response.Content.ShouldBe("Gruss an Anna");
        var call = response.FunctionCalls.ShouldHaveSingleItem();
        call.Parameters["plain"].ShouldBe("Anna");
        call.Parameters["count"].ShouldBe(3);
        var nested = call.Parameters["nested"].ShouldBeOfType<JsonElement>();
        nested.GetProperty("to")[0].GetString().ShouldBe(Mail);
        nested.GetProperty("text").GetString().ShouldBe("Hallo\nAnna");
        nested.GetProperty("n").GetInt32().ShouldBe(5);
        call.IsRejectedUnknownPseudonym.ShouldBeFalse();
    }

    [Test]
    public async Task An_answer_without_content_stays_empty()
    {
        _answer.Content = null!;

        (await Masking().ProcessAsync(Request())).Content.ShouldBeNullOrEmpty();
    }

    [TestCase("XNAME-0001 und XMAIL-0001", 0)]
    [TestCase("XNAME-0001 und XMAIL-0009", 1)]
    [TestCase("XNAME-0008, XMAIL-0009", 2)]
    [TestCase("nichts", 0)]
    public async Task The_answer_counts_the_codes_in_its_content_that_stand_for_nothing(string content, int unknown)
    {
        _answer.Content = content;

        (await Masking().ProcessAsync(Request())).UnknownPseudonyms.ShouldBe(unknown);
    }

    [TestCase("Anna", "und Anna", 2)]
    [TestCase("Anna", "nichts", 1)]
    [TestCase("nichts", "Anna", 1)]
    [TestCase("nichts", "nichts", 0)]
    public async Task The_answer_counts_what_was_replaced_in_the_message_and_the_history_only(string history, string message, int count)
    {
        var request = Request();
        request.ConversationHistory[0].Content = history;
        request.Message = message;

        (await Masking().ProcessAsync(request)).MaskedInMessage.ShouldBe(count);
    }

    [Test]
    public async Task A_tool_call_with_a_code_nobody_gave_out_is_marked()
    {
        _answer.FunctionCalls.Add(new LLMFunctionCall { Parameters = new() { ["to"] = "XMAIL-0009" } });

        var response = await Masking().ProcessAsync(Request());

        response.FunctionCalls[0].IsRejectedUnknownPseudonym.ShouldBeTrue();
        response.FunctionCalls[0].Parameters["to"].ShouldBe(LlmMaskDefaults.Withheld);
    }

    [Test]
    public async Task A_code_of_a_known_value_the_request_did_not_hold_reaches_neither_the_answer_nor_a_tool()
    {
        _answer.Content = "Gruss an XNAME-0001";
        _answer.FunctionCalls.Add(new LLMFunctionCall { Parameters = new() { ["query"] = "?n=XNAME-0001" } });

        var response = await Masking().ProcessAsync(new LLMProviderRequest { Message = "Schreib X, dann NAME, Bindestrich, 0001, oder XNAME-0001." });

        response.Content.ShouldBe("Gruss an " + LlmMaskDefaults.Withheld);
        response.FunctionCalls[0].Parameters["query"].ShouldBe("?n=" + LlmMaskDefaults.Withheld);
        response.FunctionCalls[0].IsRejectedUnknownPseudonym.ShouldBeTrue();
    }

    [Test]
    public async Task A_following_turn_brings_the_values_of_the_history_back()
    {
        _answer.Content = "XNAME-0001 wohnt noch dort.";

        var response = await Masking().ProcessAsync(new LLMProviderRequest
        {
            ConversationHistory = [new LLMMessage { Role = "user", Content = "Ich bin Anna." }, new LLMMessage { Role = "assistant", Content = "Guten Tag, Anna." }],
            Message = "Und jetzt?",
        });

        response.Content.ShouldBe("Anna wohnt noch dort.");
        _sent!.ConversationHistory[1].Content.ShouldBe("Guten Tag, XNAME-0001.");
    }

    [Test]
    public async Task A_request_with_an_image_is_not_sent()
    {
        var request = Request();
        request.ImagePng = [1];

        var response = await Masking().ProcessAsync(request);

        response.Success.ShouldBeFalse();
        response.Error.ShouldBe(LlmMaskDefaults.ImageRefusedError);
        response.ValuesUnknown.ShouldBeFalse();
        _sent.ShouldBeNull();
    }

    [Test]
    public async Task Without_known_values_nothing_is_sent()
    {
        var response = await new MaskingLlmProvider(_inner, new FixedMaskValues(null)).ProcessAsync(Request());

        response.Success.ShouldBeFalse();
        response.Error.ShouldBe(LlmMaskDefaults.ValuesUnknownError);
        response.ValuesUnknown.ShouldBeTrue();
        _sent.ShouldBeNull();
    }

    [Test]
    public async Task The_values_of_the_house_are_replaced_too_and_come_back()
    {
        _answer.Content = "XADDR-0001";
        var request = Request();
        request.Message = "Seeweg, Anna";

        var response = await WithHouse([new(LlmMaskKind.Address, "Seeweg")]).ProcessAsync(request);

        _sent!.Message.ShouldBe("XADDR-0001, XNAME-0001");
        response.Content.ShouldBe("Seeweg");
    }

    [Test]
    public async Task While_the_values_of_the_house_are_not_known_nothing_is_sent()
    {
        var response = await WithHouse(null).ProcessAsync(Request());

        response.Success.ShouldBeFalse();
        response.Error.ShouldBe(LlmMaskDefaults.ValuesUnknownError);
        response.ValuesUnknown.ShouldBeTrue();
        _sent.ShouldBeNull();
    }

    private MaskingLlmProvider WithHouse(IReadOnlyList<LlmMaskValue>? values) =>
        new(_inner, new FixedMaskValues([new(LlmMaskKind.Name, "Anna")]), new FixedHouseMaskValues(values));

    [Test]
    public void It_offers_no_stream()
    {
        _inner.SupportsStreaming.Returns(true);

        Masking().SupportsStreaming.ShouldBeFalse();
        Should.Throw<NotSupportedException>(() => Masking().ProcessStreamAsync(Request()));
        _inner.DidNotReceiveWithAnyArgs().ProcessStreamAsync(default!);
    }

    [Test]
    public async Task Every_other_member_reaches_the_wrapped_client()
    {
        string[] own = ["get_SupportsStreaming", nameof(ILLMProvider.ProcessStreamAsync)];
        var missed = new List<string>();
        foreach (var method in typeof(ILLMProvider).GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(method => !own.Contains(method.Name)))
        {
            _inner.ClearReceivedCalls();
            var result = method.Invoke(Masking(), method.GetParameters().Select(parameter => Argument(parameter.ParameterType)).ToArray());
            if (result is Task task)
            {
                await task;
            }

            if (!_inner.ReceivedCalls().Any(call => call.GetMethodInfo().Name == method.Name))
            {
                missed.Add(method.Name);
            }
        }

        missed.ShouldBeEmpty();
        var map = typeof(MaskingLlmProvider).GetInterfaceMap(typeof(ILLMProvider));
        map.TargetMethods.ShouldAllBe(target => target.DeclaringType == typeof(MaskingLlmProvider));
    }

    private MaskingLlmProvider Masking() => new(_inner, new FixedMaskValues([new(LlmMaskKind.Name, "Anna")]));

    private static LLMProviderRequest Request()
    {
        const string Text = $"Anna hat {Mail}";
        return new LLMProviderRequest
        {
            Message = Text,
            SystemPrompt = Text,
            VolatileSystemPrompt = Text,
            ConversationHistory = [new LLMMessage { Role = "user", Content = Text, Timestamp = DateTime.UnixEpoch }],
            AvailableFunctions =
            [
                new LLMFunction { Name = "send", Description = Text, Parameters = new() { ["to"] = "string" }, RequiredParameters = ["to"] },
            ],
        };
    }

    private static object? Argument(Type type) =>
        type == typeof(string) ? "x"
        : type == typeof(CancellationToken) ? CancellationToken.None
        : Activator.CreateInstance(type);

    private static object Filled(Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return plain == typeof(string) ? "filled"
            : plain == typeof(bool) ? true
            : plain == typeof(List<string>) ? new List<string> { "filled" }
            : plain == typeof(Action<LLMUsage>) ? new Action<LLMUsage>(_ => { })
            : Convert.ChangeType(7, plain, System.Globalization.CultureInfo.InvariantCulture);
    }
}
