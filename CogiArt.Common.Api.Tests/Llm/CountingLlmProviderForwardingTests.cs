// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Guards the counting wrapper: it must implement every member of the provider interface itself (a member with a default body would
/// else silently answer with that default) and hand each one on to the wrapped client. Members added later are checked as well.
/// </summary>
[TestFixture]
public class CountingLlmProviderForwardingTests
{
    [Test]
    public void The_wrapper_leaves_no_member_to_the_interface_default()
    {
        var map = typeof(CountingLlmProvider).GetInterfaceMap(typeof(ILLMProvider));

        map.InterfaceMethods.Zip(map.TargetMethods)
            .Where(pair => pair.Second.DeclaringType != typeof(CountingLlmProvider))
            .Select(pair => pair.First.Name)
            .ShouldBeEmpty();
    }

    [Test]
    public async Task Every_member_reaches_the_wrapped_client()
    {
        var missed = new List<string>();
        foreach (var method in typeof(ILLMProvider).GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            var inner = Substitute.For<ILLMProvider>();
            inner.ProcessAsync(Arg.Any<LLMProviderRequest>(), Arg.Any<CancellationToken>()).Returns(new LLMProviderResponse());
            var wrapper = new CountingLlmProvider(inner, new RecordingCallRecorder(), TimeProvider.System, NullLogger.Instance);

            var result = method.Invoke(wrapper, method.GetParameters().Select(Argument).ToArray());
            if (result is Task task)
            {
                await task;
            }
            else if (result is IAsyncEnumerable<string> stream)
            {
                await foreach (var _ in stream)
                {
                }
            }

            if (!inner.ReceivedCalls().Any(call => call.GetMethodInfo().Name == method.Name))
            {
                missed.Add(method.Name);
            }
        }

        missed.ShouldBeEmpty();
    }

    private static object? Argument(ParameterInfo parameter) =>
        parameter.ParameterType == typeof(LLMProviderRequest) ? new LLMProviderRequest()
        : parameter.ParameterType == typeof(string) ? string.Empty
        : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType)
        : Activator.CreateInstance(parameter.ParameterType);
}
