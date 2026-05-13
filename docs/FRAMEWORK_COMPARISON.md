# Framework comparison (AI Resume ATS Optimizer)

This repository implements the **same business pipeline** four ways: **Semantic Kernel**, **AutoGen for .NET**, **Kernel Memory**, and **Microsoft.Extensions.AI** (OpenAI-compatible, including **Ollama**).

## End-to-end sequence (conceptual)

```mermaid
sequenceDiagram
    participant API as ASP.NET Core API
    participant ORCH as ResumeOptimizationCoordinator
    participant PL as IResumeOptimizationPipeline
    participant LLM as OpenAI-compatible LLM
    participant DB as PostgreSQL
    participant REDIS as Redis (optional)

    API->>ORCH: OptimizeAsync(framework, resume, jd)
    ORCH->>REDIS: TryGet fingerprint+framework
    alt cache miss
        ORCH->>PL: ExecuteAsync(...)
        PL->>LLM: staged prompts / agents / RAG
        LLM-->>PL: JSON fragments / answers
        PL-->>ORCH: ResumeOptimizationResult
        ORCH->>REDIS: Set TTL cache
    end
    ORCH->>DB: persist OptimizationRun
    ORCH-->>API: structured JSON result
```

## What each framework optimizes for

| Framework | Core abstraction | Orchestration style | Memory story | Typical sweet spot |
|-----------|------------------|---------------------|--------------|--------------------|
| **Semantic Kernel** | `Kernel`, plugins, prompts | Prompt + functions + filters; host controls step order | `ChatHistory`/memory connectors; this sample uses staged prompts + a plugin | Enterprise copilots, deterministic pipelines, SK ecosystem |
| **AutoGen for .NET** | `IAgent`, messages | Conversational agents; explicit rounds/middleware | You bring memory (DB/vector); AutoGen coordinates messages | Multi-agent negotiation, role separation, research loops |
| **Kernel Memory** | `IKernelMemory` | Ingestion + retrieval + answer | Built-in chunking, embeddings, citations | RAG-heavy knowledge bases, auditability of sources |
| **Microsoft.Extensions.AI** | `IChatClient` | App-level orchestration (your code) | None by default; pair with KM/DB/cache | Library-neutral chat + DI + telemetry + streaming |

## Production readiness (honest scoring)

Scores are **relative** (not comparable to unrelated stacks) and assume you add hardening (auth, quotas, evals, tracing backends).

| Framework | Score (1-5) | Biggest real-world risks |
|-----------|------------|--------------------------|
| Semantic Kernel | 4 | Tool-call loops, prompt drift, connector versioning |
| AutoGen | 3-4 | Agent termination, message explosion, multi-agent complexity |
| Kernel Memory | 4 | Index lifecycle cost, ingestion latency, storage choices |
| Microsoft.Extensions.AI | 4-5 | You must supply orchestration, guardrails, and memory |

## LangGraph / CrewAI / microservices (mental model)

- **LangGraph**: graph-native orchestration + state machine; closest analog in .NET is **explicit state machines** or external workflow engines—not built into SK/MEAI by default.
- **CrewAI**: role-heavy agent teams; closest analog here is **AutoGen** multi-agent patterns (this repo demonstrates sequential agents; group chat is the next step).
- **Enterprise microservices**: none of these replace **BFF + domain services + sagas**; they orchestrate **LLM work** inside a service boundary.

## Orchestration-first vs LLM-first

- **Semantic Kernel / AutoGen / Kernel Memory**: **orchestration-first** (framework steers control flow around the model).
- **Microsoft.Extensions.AI**: **LLM-first transport** (you steer control flow; MEAI standardizes clients, options, streaming, and middleware).

## When NOT to use each

- **SK**: you only need a raw chat client with no plugins/filters—MEAI is simpler.
- **AutoGen**: single-shot completions with no agent value—adds complexity without benefit.
- **Kernel Memory**: tiny prompts where RAG adds latency and no grounding win.
- **MEAI alone**: complex multi-step workflows without you building a workflow engine/state store.

## Edge cases demonstrated in code (where to look)

- **Timeouts**: `CancellationTokenSource.CancelAfter` in pipelines.
- **Invalid JSON**: `ModelJsonExtractor` + typed DTO stages.
- **Tool failure**: Semantic Kernel plugin try/catch path.
- **Agent loops**: `MaxAgentRounds` in options (extend AutoGen with `maxRound` caps).
- **Concurrency / isolation**: per-request Kernel Memory index + delete in `finally`.
- **Retry storms**: rate limiter on `/api/optimize` + Polly package present for HTTP extensions (extend as needed).
