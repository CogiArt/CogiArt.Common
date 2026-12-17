// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Options;
using Klacks.Common.Api.Core;

namespace Klacks.Common.Api.Llm.Tasks;

/// <summary>
/// The tasks the app declared in its options, in declaration order. Only a declared key can be resolved, listed or set.
/// </summary>
/// <param name="options">The library options; their LLM tasks are read once</param>
public sealed class LlmTaskRegistry(IOptions<KlacksCommonOptions> options)
{
    private readonly IReadOnlyList<KcLlmTask> _tasks = [.. options.Value.Llm.Tasks];

    public IReadOnlyList<KcLlmTask> Tasks => _tasks;

    public bool IsDeclared(string key) => _tasks.Any(task => string.Equals(task.Key, key, StringComparison.Ordinal));
}