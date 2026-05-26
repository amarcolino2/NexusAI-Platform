# Test Strategy — NexusAI Platform

## Table of Contents

1. [Testing Philosophy](#1-testing-philosophy)
2. [Test Pyramid](#2-test-pyramid)
3. [Unit Tests](#3-unit-tests)
4. [Integration Tests](#4-integration-tests)
5. [Architecture Tests](#5-architecture-tests)
6. [Contract Tests](#6-contract-tests)
7. [AI Evaluation Tests](#7-ai-evaluation-tests)
8. [End-to-End Tests](#8-end-to-end-tests)
9. [Performance Tests](#9-performance-tests)
10. [Test Infrastructure](#10-test-infrastructure)

---

## 1. Testing Philosophy

### Core Principles

1. **Test behavior, not implementation** — Tests should verify that the system does the right thing, not how it does it
2. **Fast feedback loops** — Unit tests must run in milliseconds; full suite in < 5 minutes in CI
3. **Tests are production code** — Same code quality standards apply: DRY, readability, maintainability
4. **AI tests are non-deterministic** — AI eval tests use semantic similarity and score thresholds, not exact matching
5. **Architecture tests prevent rot** — Automated fitness functions enforce architectural rules

### Coverage Targets

| Layer | Minimum Coverage | Rationale |
|-------|-----------------|-----------|
| Domain Logic | 95% | Core business rules must be exhaustively tested |
| Application Layer | 85% | Command/query handlers are core value |
| Infrastructure Adapters | 70% | Tested primarily through integration tests |
| API Controllers | 80% | Integration tested end-to-end |
| Go Service | 80% | Both unit and benchmark tests |

---

## 2. Test Pyramid

```
                          ▲
                         /E\
                        /2E \    E2E Tests (10)
                       / End \   ← Full workflow, staging env
                      /  to   \
                     /   End   \
                    /___________\
                   /             \
                  /  Integration  \  Integration Tests (100+)
                 /    Tests        \ ← Real DB, real Redis, Testcontainers
                /___________________\
               /                     \
              /     Unit Tests         \  Unit Tests (500+)
             /   (Fast, Isolated)       \ ← Domain logic, pure functions
            /_____________________________\
           /                               \
          /   Architecture + Contract Tests  \
         /_____________________________________ \
```

---

## 3. Unit Tests

### Domain Layer Tests (Most Critical)

```csharp
// tests/unit/NexusAI.Modules.KnowledgeBase.Domain.Tests/

public class KnowledgeBaseTests
{
    [Fact]
    public void Create_WithValidParameters_ShouldSucceed()
    {
        // Arrange
        var workspaceId = WorkspaceId.New();
        var config = ChunkingConfiguration.Default;

        // Act
        var kb = KnowledgeBase.Create(
            name: "HR Policies",
            workspaceId: workspaceId,
            chunkingConfig: config,
            embeddingModelId: "text-embedding-3-small");

        // Assert
        kb.Name.Value.Should().Be("HR Policies");
        kb.IndexStatus.Should().Be(KnowledgeBaseIndexStatus.Empty);
        kb.Status.Should().Be(KnowledgeBaseStatus.Active);
        kb.DomainEvents.Should().ContainSingle(e => e is KnowledgeBaseCreatedEvent);
    }

    [Fact]
    public void Create_WithChunkOverlapExceedingHalfChunkSize_ShouldThrow()
    {
        // Arrange & Act
        var act = () => KnowledgeBase.Create(
            name: "Test KB",
            workspaceId: WorkspaceId.New(),
            chunkingConfig: new ChunkingConfiguration
            {
                ChunkSize = 512,
                ChunkOverlap = 300 // > 50% of 512 — should fail
            },
            embeddingModelId: "text-embedding-3-small");

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("*overlap*cannot exceed 50%*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Create_WithInvalidName_ShouldThrow(string? name)
    {
        var act = () => KnowledgeBase.Create(
            name: name!,
            workspaceId: WorkspaceId.New(),
            chunkingConfig: ChunkingConfiguration.Default,
            embeddingModelId: "text-embedding-3-small");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Archive_WhenActive_ShouldChangeStatus()
    {
        // Arrange
        var kb = KnowledgeBaseFixtures.CreateActive();

        // Act
        kb.Archive();

        // Assert
        kb.Status.Should().Be(KnowledgeBaseStatus.Archived);
        kb.DomainEvents.Should().ContainSingle(e => e is KnowledgeBaseArchivedEvent);
    }

    [Fact]
    public void Archive_WhenAlreadyArchived_ShouldThrow()
    {
        var kb = KnowledgeBaseFixtures.CreateArchived();
        kb.ClearDomainEvents();

        var act = () => kb.Archive();

        act.Should().Throw<DomainException>().WithMessage("*already archived*");
    }
}
```

### Value Object Tests

```csharp
public class EmailTests
{
    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("user.name+tag@example.co.uk", true)]
    [InlineData("invalid-email", false)]
    [InlineData("@example.com", false)]
    [InlineData("user@", false)]
    public void Create_ShouldValidateEmailFormat(string email, bool isValid)
    {
        var result = Email.TryCreate(email);
        result.IsSuccess.Should().Be(isValid);
    }

    [Fact]
    public void TwoEmailsWithSameValue_ShouldBeEqual()
    {
        var email1 = Email.TryCreate("user@example.com").Value!;
        var email2 = Email.TryCreate("user@example.com").Value!;

        email1.Should().Be(email2);
        (email1 == email2).Should().BeTrue();
    }
}
```

### Application Layer Tests

```csharp
public class UploadDocumentCommandHandlerTests
{
    private readonly Mock<IKnowledgeBaseRepository> _kbRepoMock = new();
    private readonly Mock<IDocumentRepository> _docRepoMock = new();
    private readonly Mock<IStorageService> _storageMock = new();
    private readonly Mock<IEventBus> _eventBusMock = new();
    private readonly UploadDocumentCommandHandler _handler;

    public UploadDocumentCommandHandlerTests()
    {
        _handler = new UploadDocumentCommandHandler(
            _kbRepoMock.Object,
            _docRepoMock.Object,
            _storageMock.Object,
            _eventBusMock.Object,
            new DateTimeProvider());
    }

    [Fact]
    public async Task Handle_WithValidCommand_ShouldCreateDocumentAndPublishEvent()
    {
        // Arrange
        var kb = KnowledgeBaseFixtures.CreateActive();
        _kbRepoMock.Setup(r => r.FindByIdAsync(It.IsAny<KnowledgeBaseId>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(kb);
        _storageMock.Setup(s => s.StoreAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync("workspaces/ws-id/doc-id/file.pdf");

        var command = new UploadDocumentCommand
        {
            KnowledgeBaseId = kb.Id.Value,
            FileName = "policy.pdf",
            MimeType = "application/pdf",
            FileSizeBytes = 1024 * 100,
            FileStream = new MemoryStream(new byte[100])
        };

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.FileName.Should().Be("policy.pdf");
        _docRepoMock.Verify(r => r.SaveAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventBusMock.Verify(b => b.PublishAsync(It.IsAny<DocumentUploadedEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenKnowledgeBaseNotFound_ShouldReturnNotFoundError()
    {
        _kbRepoMock.Setup(r => r.FindByIdAsync(It.IsAny<KnowledgeBaseId>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync((KnowledgeBase?)null);

        var command = UploadDocumentCommandFixtures.Valid();

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }
}
```

---

## 4. Integration Tests

### Testcontainers Setup

```csharp
// tests/integration/NexusAI.Integration.Tests/

[Collection("Integration")]
public class DocumentIngestionIntegrationTests : IClassFixture<IntegrationTestFixture>
{
    private readonly IntegrationTestFixture _fixture;
    private readonly HttpClient _client;

    public DocumentIngestionIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
        _client = fixture.CreateClient();
    }

    [Fact]
    public async Task UploadDocument_ShouldBeAvailableForSearch_AfterIngestion()
    {
        // Arrange: Create KB via API
        var kb = await _client.PostAsJsonAsync<KnowledgeBaseDto>(
            "/api/v1/knowledge-bases",
            new { name = "Test KB", chunkingStrategy = "Recursive" });

        // Act: Upload document
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent("text/plain"), "mimeType");
        content.Add(new StreamContent(TestDocuments.SamplePolicy), "file", "policy.txt");

        var uploadResponse = await _client.PostAsync(
            $"/api/v1/knowledge-bases/{kb.KnowledgeBaseId}/documents", content);
        var document = await uploadResponse.Content.ReadFromJsonAsync<DocumentDto>();

        // Wait for async processing (with timeout)
        await WaitForDocumentIndexedAsync(document!.DocumentId, timeout: TimeSpan.FromSeconds(30));

        // Assert: Document is searchable
        var searchResponse = await _client.PostAsJsonAsync<VectorSearchResultDto>(
            $"/api/v1/knowledge-bases/{kb.KnowledgeBaseId}/search",
            new { query = "refund policy", topK = 5 });

        searchResponse.Hits.Should().NotBeEmpty();
        searchResponse.Hits.First().Score.Should().BeGreaterThan(0.7f);
    }
}

// Integration Test Fixture with Testcontainers
public class IntegrationTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private MongoDbContainer _mongoContainer = null!;
    private RedisContainer _redisContainer = null!;

    public async Task InitializeAsync()
    {
        _mongoContainer = new MongoDbBuilder()
            .WithImage("mongo:7.0")
            .Build();

        _redisContainer = new RedisBuilder()
            .WithImage("redis:7-alpine")
            .Build();

        await Task.WhenAll(
            _mongoContainer.StartAsync(),
            _redisContainer.StartAsync()
        );
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MONGODB_CONNECTION_STRING"] = _mongoContainer.GetConnectionString(),
                ["REDIS_CONNECTION_STRING"] = _redisContainer.GetConnectionString(),
                ["OPENAI_API_KEY"] = "sk-test-mock", // mocked
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Replace OpenAI with mock
            services.RemoveAll<ILlmProvider>();
            services.AddSingleton<ILlmProvider, MockLlmProvider>();
            services.RemoveAll<IEmbeddingProvider>();
            services.AddSingleton<IEmbeddingProvider, MockEmbeddingProvider>();
        });
    }

    public async Task DisposeAsync()
    {
        await _mongoContainer.StopAsync();
        await _redisContainer.StopAsync();
    }
}
```

---

## 5. Architecture Tests

```csharp
// tests/architecture/NexusAI.Architecture.Tests/

public class ModuleArchitectureTests
{
    [Fact]
    public void DomainLayer_ShouldHaveNoDependencyOnApplicationLayer()
    {
        Types.InAssembly(KnowledgeBaseDomainAssembly)
            .ShouldNot().HaveDependencyOn(KnowledgeBaseApplicationNamespace)
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void DomainLayer_ShouldHaveNoDependencyOnInfrastructureLayer()
    {
        Types.InAssembly(KnowledgeBaseDomainAssembly)
            .ShouldNot().HaveDependencyOn(KnowledgeBaseInfrastructureNamespace)
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void ApplicationLayer_ShouldHaveNoDependencyOnInfrastructureLayer()
    {
        Types.InAssembly(KnowledgeBaseApplicationAssembly)
            .ShouldNot().HaveDependencyOn(KnowledgeBaseInfrastructureNamespace)
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void AIOrchestrationModule_ShouldOnlyAccessKnowledgeBaseViaContracts()
    {
        Types.InAssembly(AIOrchestrationAssembly)
            .ShouldNot().HaveDependencyOn("NexusAI.Modules.KnowledgeBase.Domain")
            .And().ShouldNot().HaveDependencyOn("NexusAI.Modules.KnowledgeBase.Application")
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void AllCommandHandlers_ShouldBeInApplicationLayer()
    {
        Types.InAssemblies(AllModuleAssemblies)
            .That().ImplementInterface(typeof(ICommandHandler<,>))
            .Should().ResideInNamespaceContaining(".Application.")
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void AllAggregates_ShouldBeInDomainLayer()
    {
        Types.InAssemblies(AllModuleAssemblies)
            .That().Inherit(typeof(AggregateRoot<>))
            .Should().ResideInNamespaceContaining(".Domain.")
            .GetResult().IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void AllRepositoryInterfaces_ShouldBeInDomainLayer()
    {
        Types.InAssemblies(AllModuleAssemblies)
            .That().HaveNameEndingWith("Repository")
            .And().AreInterfaces()
            .Should().ResideInNamespaceContaining(".Domain.")
            .GetResult().IsSuccessful.Should().BeTrue();
    }
}
```

---

## 6. Contract Tests

```csharp
// Verify module contract implementations match their interfaces

public class ModuleContractTests
{
    [Fact]
    public void KnowledgeBaseModule_ShouldImplementIKnowledgeBaseModule()
    {
        typeof(KnowledgeBaseModuleFacade)
            .Should().Implement<IKnowledgeBaseModule>();
    }

    [Fact]
    public void EmbeddingsModule_ContractDtos_ShouldBeSerializable()
    {
        // All contract DTOs must be JSON serializable (for future microservice extraction)
        var contractTypes = typeof(IEmbeddingsModule).Assembly
            .GetTypes()
            .Where(t => t.Namespace?.Contains("Contracts") == true && t.IsClass);

        foreach (var type in contractTypes)
        {
            var instance = Activator.CreateInstance(type);
            var json = JsonSerializer.Serialize(instance);
            var deserialized = JsonSerializer.Deserialize(json, type);
            deserialized.Should().NotBeNull();
        }
    }
}
```

---

## 7. AI Evaluation Tests

AI tests are non-deterministic. They use **semantic similarity thresholds** and **LLM-as-judge** patterns.

```csharp
// tests/ai-evaluation/NexusAI.AIEvaluation.Tests/

public class RagPipelineEvaluationTests : IClassFixture<AIEvalTestFixture>
{
    private readonly AIEvalTestFixture _fixture;

    [Theory]
    [MemberData(nameof(RefundPolicyTestCases))]
    public async Task RagPipeline_ShouldReturnRelevantAnswer(RagTestCase testCase)
    {
        // Act
        var result = await _fixture.RagPipeline.ExecuteAsync(new RagRequest
        {
            Query = testCase.Question,
            KnowledgeBaseId = _fixture.PolicyKnowledgeBaseId
        });

        // Assert: Answer relevance (semantic similarity to expected answer)
        var relevanceScore = await _fixture.EvaluationService.MeasureRelevanceAsync(
            testCase.Question, result.Answer);
        relevanceScore.Should().BeGreaterThan(0.75f,
            because: $"Answer should be relevant to question: {testCase.Question}");

        // Assert: Faithfulness (answer is grounded in retrieved context)
        var faithfulness = await _fixture.EvaluationService.MeasureFaithfulnessAsync(
            result.Answer, result.Citations.Select(c => c.Excerpt).ToList());
        faithfulness.Should().BeGreaterThan(0.80f,
            because: "Answer should be grounded in retrieved documents");

        // Assert: Source attribution (at least one citation)
        result.Citations.Should().NotBeEmpty(
            because: "RAG answers must cite sources");
    }

    [Fact]
    public async Task RagPipeline_WhenAnswerNotInKnowledgeBase_ShouldAcknowledgeUnknown()
    {
        var result = await _fixture.RagPipeline.ExecuteAsync(new RagRequest
        {
            Query = "What is the airspeed velocity of an unladen swallow?",
            KnowledgeBaseId = _fixture.PolicyKnowledgeBaseId
        });

        // The answer should acknowledge it doesn't know (not hallucinate)
        var grounded = await _fixture.EvaluationService.IsGroundedInContextAsync(
            result.Answer, result.Citations.Select(c => c.Excerpt).ToList());

        result.Answer.Should().ContainAny(
            "I don't have information",
            "not in the knowledge base",
            "cannot find",
            "not available in the provided context");
    }

    [Fact]
    public async Task EmbeddingGeneration_ShouldProduceConsistentVectors()
    {
        // Same text should produce the same (or very similar) embeddings
        var text = "The refund policy allows 30 days for returns.";
        var embedding1 = await _fixture.EmbeddingProvider.GenerateAsync(text, CancellationToken.None);
        var embedding2 = await _fixture.EmbeddingProvider.GenerateAsync(text, CancellationToken.None);

        var similarity = CosineSimilarity(embedding1, embedding2);
        similarity.Should().BeGreaterThan(0.999f, "Same text should produce near-identical embeddings");
    }

    public static IEnumerable<object[]> RefundPolicyTestCases()
    {
        yield return [new RagTestCase("What is the return window?", "30 days")];
        yield return [new RagTestCase("How do I request a refund?", "contact customer service")];
        yield return [new RagTestCase("Is there a restocking fee?", "no restocking fee")];
    }
}
```

### RAG Evaluation Metrics (RAGAS-inspired)

```csharp
public class RagEvaluationService
{
    // Faithfulness: Claims in the answer are supported by the context
    public async Task<float> MeasureFaithfulnessAsync(
        string answer, IReadOnlyList<string> contextChunks, CancellationToken ct)
    {
        var prompt = $"""
            Given the following context and answer, determine what fraction of claims 
            in the answer are supported by the context. Return a score between 0 and 1.
            
            Context: {string.Join("\n\n", contextChunks)}
            Answer: {answer}
            
            Score (0.0-1.0):
            """;

        var response = await _evaluationLlm.CompleteAsync(prompt, ct);
        return float.Parse(response.Content.Trim());
    }

    // Answer Relevancy: How relevant is the answer to the question?
    public async Task<float> MeasureRelevanceAsync(
        string question, string answer, CancellationToken ct)
    {
        // Generate N reverse questions from the answer, measure similarity to original
        var reverseQuestionsPrompt = $"Generate 3 questions that this answer would address:\n{answer}";
        var reverseQuestionsResponse = await _evaluationLlm.CompleteAsync(reverseQuestionsPrompt, ct);
        var reverseQuestions = ParseQuestions(reverseQuestionsResponse.Content);

        var questionEmbedding = await _embeddingProvider.GenerateAsync(question, ct);
        var reverseEmbeddings = await _embeddingProvider.GenerateBatchAsync(reverseQuestions, ct);

        return reverseEmbeddings.Average(re => CosineSimilarity(questionEmbedding, re));
    }
}
```

---

## 8. End-to-End Tests

```csharp
// tests/e2e/ — Playwright-based E2E tests against staging environment

public class ConversationE2ETests : PlaywrightTest
{
    [Test]
    public async Task CompleteRagConversation_ShouldWorkEndToEnd()
    {
        var page = await Browser.NewPageAsync();

        // 1. Login
        await page.GotoAsync("https://staging.nexusai.io");
        await page.FillAsync("[data-testid=email]", TestUsers.AiEngineer.Email);
        await page.FillAsync("[data-testid=password]", TestUsers.AiEngineer.Password);
        await page.ClickAsync("[data-testid=login-button]");
        await page.WaitForURLAsync("**/dashboard");

        // 2. Navigate to conversation
        await page.ClickAsync("[data-testid=new-conversation-button]");
        await page.SelectOptionAsync("[data-testid=knowledge-base-selector]", "hr-policies");

        // 3. Send message and verify streaming response
        await page.FillAsync("[data-testid=message-input]", "What is the refund policy?");
        await page.ClickAsync("[data-testid=send-button]");

        // 4. Wait for streaming response to complete
        await page.WaitForSelectorAsync("[data-testid=message-complete]", 
            new() { Timeout = 30_000 });

        // 5. Assert response content and citations
        var response = await page.TextContentAsync("[data-testid=assistant-message]");
        response.Should().NotBeNullOrEmpty();

        var citations = await page.QuerySelectorAllAsync("[data-testid=citation]");
        citations.Should().NotBeEmpty();
    }
}
```

---

## 9. Performance Tests

### Load Testing with k6

```javascript
// tests/performance/rag-pipeline.js

import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate, Trend } from 'k6/metrics';

const ragLatency = new Trend('rag_latency', true);
const ragErrors = new Rate('rag_errors');

export const options = {
  scenarios: {
    steady_load: {
      executor: 'constant-arrival-rate',
      rate: 10,            // 10 requests per second
      timeUnit: '1s',
      duration: '5m',
      preAllocatedVUs: 50,
    },
    peak_load: {
      executor: 'ramping-arrival-rate',
      startRate: 10,
      timeUnit: '1s',
      preAllocatedVUs: 200,
      stages: [
        { target: 50, duration: '2m' },   // ramp up
        { target: 50, duration: '5m' },   // hold peak
        { target: 10, duration: '2m' },   // ramp down
      ],
      startTime: '6m',
    },
  },
  thresholds: {
    'rag_latency': ['p(95)<3000'],  // P95 < 3 seconds
    'rag_errors': ['rate<0.01'],     // Error rate < 1%
  },
};

export default function () {
  const start = Date.now();
  const response = http.post(
    `${__ENV.BASE_URL}/api/v1/conversations/${__ENV.CONV_ID}/messages`,
    JSON.stringify({
      content: 'What is the employee leave policy?',
      knowledgeBaseId: __ENV.KB_ID,
    }),
    {
      headers: {
        'Authorization': `Bearer ${__ENV.ACCESS_TOKEN}`,
        'Content-Type': 'application/json',
      },
      timeout: '30s',
    }
  );

  ragLatency.add(Date.now() - start);
  ragErrors.add(response.status !== 200);

  check(response, {
    'status is 200': (r) => r.status === 200,
    'has citations': (r) => JSON.parse(r.body).citations?.length > 0,
  });

  sleep(0.1);
}
```

---

## 10. Test Infrastructure

### CI Test Pipeline

```yaml
# .github/workflows/test.yml
name: Test Suite

on: [push, pull_request]

jobs:
  unit-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: '9.0.x' }
      - run: dotnet test tests/unit/ --collect:"XPlat Code Coverage" --logger trx

  architecture-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - run: dotnet test tests/architecture/ --logger trx

  integration-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - run: dotnet test tests/integration/ --logger trx
    # Testcontainers spins up real MongoDB and Redis — no external deps needed

  go-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-go@v5
        with: { go-version: '1.23' }
      - run: |
          cd services/nexus-stream
          go test ./... -race -coverprofile=coverage.out
          go tool cover -html=coverage.out -o coverage.html

  ai-evaluation-tests:
    runs-on: ubuntu-latest
    if: github.ref == 'refs/heads/main'  # Only on main branch (slower, uses real AI)
    env:
      OPENAI_API_KEY: ${{ secrets.OPENAI_API_KEY_TEST }}
    steps:
      - uses: actions/checkout@v4
      - run: dotnet test tests/ai-evaluation/ --logger trx
```
