namespace EVIL.Assessment.Tests.SVM.LSP;

using EVIL.SVM.LanguageServer;
using Shouldly;

[TestFixture]
public class DocumentStoreTests
{
    [Test]
    public void OpenChangeAndClose_WhileDocumentIsOpen_ExposeCurrentSnapshotOnly()
    {
        const string uri = "file:///document-store.vil";
        var store = new EvilDocumentStore();

        store.Open(uri, 1, "first", out _);
        store.TryGetSnapshot(uri, out var opened).ShouldBeTrue();
        opened.ShouldNotBeNull();
        opened.Uri.ShouldBe(uri);
        opened.Version.ShouldBe(1);
        opened.Text.ShouldBe("first");

        store.TryChange(uri, 2, "second", out _, out _).ShouldBeTrue();
        store.TryGetSnapshot(uri, out var changed).ShouldBeTrue();
        changed.ShouldNotBeNull();
        changed.Version.ShouldBe(2);
        changed.Text.ShouldBe("second");

        store.Close(uri, out _);
        store.TryGetSnapshot(uri, out var closed).ShouldBeFalse();
        closed.ShouldBeNull();
    }

    [Test]
    public void Change_WithMissingStaleOrCurrentVersion_AcceptsOnlyCurrentDocument()
    {
        const string uri = "file:///versioned-document.vil";
        var store = new EvilDocumentStore();

        store.TryChange(uri, 1, "missing", out _, out _).ShouldBeFalse();
        store.Open(uri, 2, "current", out _);

        store.TryChange(uri, 1, "stale", out _, out _).ShouldBeFalse();
        store.TryChange(uri, 2, "same-version", out _, out _).ShouldBeTrue();

        store.TryGetSnapshot(uri, out var snapshot).ShouldBeTrue();
        snapshot.ShouldNotBeNull();
        snapshot.Version.ShouldBe(2);
        snapshot.Text.ShouldBe("same-version");
    }

    [Test]
    public void RemoveClosed_AfterDocumentReopens_PreservesNewGeneration()
    {
        const string uri = "file:///reopened-document.vil";
        var store = new EvilDocumentStore();
        store.Open(uri, 1, "before-close", out _);

        var closingState = store.Close(uri, out var closeGeneration);
        store.Open(uri, 1, "after-reopen", out _);

        store.RemoveClosed(uri, closingState, closeGeneration).ShouldBeFalse();
        store.TryGetSnapshot(uri, out var snapshot).ShouldBeTrue();
        snapshot.ShouldNotBeNull();
        snapshot.Text.ShouldBe("after-reopen");
    }
}