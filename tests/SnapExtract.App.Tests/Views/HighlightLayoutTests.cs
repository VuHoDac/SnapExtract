using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SnapExtract.App.Tests.ViewModels;
using SnapExtract.App.ViewModels;
using SnapExtract.App.Views;
using SnapExtract.Application.Export;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using SnapExtract.Core.Settings;
using Xunit;

namespace SnapExtract.App.Tests.Views;

// Lays out the real WorkspaceView without a window; geometry only, colours and tooltips need a visual check.
public sealed class HighlightLayoutTests
{
    private const int PageWidth = 2000;
    private const int PageHeight = 1500;
    private const double Tolerance = 0.01;

    private static readonly BoundingBox[] LowConfidenceBoxes = [new(100, 200, 300, 40), new(1500, 1300, 120, 30)];

    [Theory]
    [InlineData(0.25)]
    [InlineData(1.0)]
    [InlineData(3.0)]
    public Task Highlights_CoverTheirWordsAtEveryZoom(double zoom) => StaDispatcher.RunAsync(async () =>
    {
        var scene = await Scene.CreateAsync(zoom);

        var highlights = scene.Highlights();

        Assert.Equal(LowConfidenceBoxes.Length, highlights.Length);
        var imageOnScreen = scene.OnScreen(scene.Image);
        Assert.Equal(PageWidth * zoom, imageOnScreen.Width, Tolerance);
        for (var i = 0; i < highlights.Length; i++)
        {
            var box = LowConfidenceBoxes[i];
            AssertRect(new Rect(box.X, box.Y, box.Width, box.Height), scene.OnImage(highlights[i]));
            AssertRect(
                new Rect(imageOnScreen.X + (box.X * zoom), imageOnScreen.Y + (box.Y * zoom), box.Width * zoom, box.Height * zoom),
                scene.OnScreen(highlights[i]));
        }
    });

    [Fact]
    public Task Scrolling_MovesHighlightsTogetherWithTheImage() => StaDispatcher.RunAsync(async () =>
    {
        var scene = await Scene.CreateAsync(zoom: 1.0);
        var highlight = scene.Highlights()[0];
        var before = scene.OnScreen(highlight);

        scene.Scroll.ScrollToHorizontalOffset(150);
        scene.Scroll.ScrollToVerticalOffset(120);
        await scene.LayoutAsync();

        Assert.Equal(150, scene.Scroll.HorizontalOffset, Tolerance);
        Assert.Equal(120, scene.Scroll.VerticalOffset, Tolerance);
        AssertRect(new Rect(before.X - 150, before.Y - 120, before.Width, before.Height), scene.OnScreen(highlight));
        var box = LowConfidenceBoxes[0];
        AssertRect(new Rect(box.X, box.Y, box.Width, box.Height), scene.OnImage(highlight));
    });

    [Fact]
    public Task ImportingANewImage_RemovesTheHighlights() => StaDispatcher.RunAsync(async () =>
    {
        var scene = await Scene.CreateAsync(zoom: 1.0);
        Assert.NotEmpty(scene.Highlights());

        await scene.Workspace.ImportFileAsync("second.png");
        await scene.LayoutAsync();

        Assert.Empty(scene.Highlights());
    });

    private static void AssertRect(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Width, actual.Width, Tolerance);
        Assert.Equal(expected.Height, actual.Height, Tolerance);
    }

    private sealed class Scene
    {
        private readonly WorkspaceView _view;

        private Scene(WorkspaceView view, WorkspaceViewModel workspace)
        {
            _view = view;
            Workspace = workspace;
        }

        public WorkspaceViewModel Workspace { get; }

        public ScrollViewer Scroll => (ScrollViewer)_view.FindName("PreviewScroll");

        public Image Image => Descendants(Scroll).OfType<Image>().Single();

        // Import -> OCR with two low-confidence words and one good word -> fixed zoom -> layout.
        public static async Task<Scene> CreateAsync(double zoom)
        {
            var engine = new FakeOcrEngine();
            var import = new FakeImportService
            {
                CreatePage = () => new PageImage(1, PageWidth, PageHeight, PageWidth, PagePixelFormat.Gray8, 300, new byte[PageWidth * PageHeight]),
            };
            var picker = new FakeFilePicker();
            var textResult = new TextResultViewModel(
                engine, new AppSettings(), new FakeClipboard(), new FakeConfirmation(), picker, new TextFileExporter());
            var workspace = new WorkspaceViewModel(import, picker, textResult);
            var scene = new Scene(new WorkspaceView { DataContext = workspace }, workspace);

            await workspace.ImportFileAsync("first.png");
            var run = textResult.RunOcrCommand.ExecuteAsync(null);
            engine.LastRun.Completion.SetResult(OcrSamples.Result(
                new OcrWord("low", LowConfidenceBoxes[0], new Confidence(0.2f), 0, 0, 0),
                new OcrWord("good", new BoundingBox(500, 200, 200, 40), new Confidence(0.95f), 0, 0, 1),
                new OcrWord("poor", LowConfidenceBoxes[1], new Confidence(0.4f), 0, 1, 0)));
            await run;

            // Lay out first: the initial viewport size would otherwise re-apply fit-to-window over the chosen zoom.
            await scene.LayoutAsync();
            workspace.IsFitToWindow = false;
            workspace.Zoom = zoom;
            await scene.LayoutAsync();
            return scene;
        }

        // Bindings and scrolling are applied through the dispatcher, so drain it between layout passes.
        public async Task LayoutAsync()
        {
            for (var pass = 0; pass < 2; pass++)
            {
                _view.Measure(new Size(1200, 700));
                _view.Arrange(new Rect(0, 0, 1200, 700));
                _view.UpdateLayout();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
        }

        // Highlights are the only borders in the preview whose data is an OCR word.
        public Border[] Highlights() => Descendants(Scroll).OfType<Border>().Where(b => b.DataContext is OcrWord).ToArray();

        public Rect OnImage(FrameworkElement element) => BoundsIn(element, Image);

        public Rect OnScreen(FrameworkElement element) => BoundsIn(element, Scroll);

        private static Rect BoundsIn(FrameworkElement element, Visual reference)
            => element.TransformToVisual(reference).TransformBounds(new Rect(element.RenderSize));

        private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (var descendant in Descendants(child))
                {
                    yield return descendant;
                }
            }
        }
    }
}
