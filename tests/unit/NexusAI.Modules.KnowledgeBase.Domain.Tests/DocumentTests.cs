using FluentAssertions;
using NexusAI.Modules.KnowledgeBase.Domain.Aggregates;
using NexusAI.Modules.KnowledgeBase.Domain.Events;

namespace NexusAI.Modules.KnowledgeBase.Domain.Tests;

public class DocumentTests
{
    [Fact]
    public void Create_NewDocument_HasPendingStatusAndRaisesUploadedEvent()
    {
        var doc = Document.Create(
            knowledgeBaseId: Guid.NewGuid(),
            fileName: "report.pdf",
            contentType: "application/pdf",
            fileSizeBytes: 204_800L,
            storagePath: "/files/abc_report.pdf");

        doc.Status.Should().Be(DocumentStatus.Pending);
        doc.FileName.Should().Be("report.pdf");
        doc.FileSizeBytes.Should().Be(204_800L);
        doc.DomainEvents.Should().ContainSingle(e => e is DocumentUploadedEvent);
    }

    [Fact]
    public void MarkAsProcessing_TransitionsToProcessingStatus()
    {
        var doc = CreateTestDocument();
        doc.MarkAsProcessing();

        doc.Status.Should().Be(DocumentStatus.Processing);
    }

    [Fact]
    public void MarkAsProcessed_TransitionsToProcessedWithChunkCount()
    {
        var doc = CreateTestDocument();
        doc.MarkAsProcessing();
        doc.MarkAsProcessed(chunkCount: 42);

        doc.Status.Should().Be(DocumentStatus.Processed);
        doc.ChunkCount.Should().Be(42);
        doc.ProcessedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkAsFailed_TransitionsToFailedWithErrorMessage()
    {
        var doc = CreateTestDocument();
        doc.MarkAsFailed("Unsupported file type");

        doc.Status.Should().Be(DocumentStatus.Failed);
        doc.ErrorMessage.Should().Be("Unsupported file type");
    }

    private static Document CreateTestDocument() =>
        Document.Create(
            knowledgeBaseId: Guid.NewGuid(),
            fileName: "test.pdf",
            contentType: "application/pdf",
            fileSizeBytes: 1024L,
            storagePath: "/files/test.pdf");
}

