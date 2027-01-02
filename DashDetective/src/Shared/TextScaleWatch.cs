using Avalonia;
using Avalonia.Controls;
using System;

namespace DashDetective.Shared;

/// <summary>
/// Tells a view what the text scale is, for pixel minimums and layouts that have to follow it. The type
/// scale rewrites the <c>TextSize*</c> resources and nothing else, so the Caption rung measured against
/// its 100 % size is the scale. A view acts on it itself, or reports it to its view model, which has no way
/// to read a resource.
/// </summary>
internal static class TextScaleWatch {
    /// <summary>The Caption rung's size, in px at 100 % text.</summary>
    internal const double ReferenceFontSize = 12;

    private const string Key = "TextSizeCaption";

    /// <summary>The text scale a Caption size implies, 1 at 100 %. An unusable size reads as 1 rather
    /// than hiding columns.</summary>
    internal static double ScaleOf(double captionFontSize) =>
        double.IsFinite(captionFontSize) && captionFontSize > 0 ? captionFontSize / ReferenceFontSize : 1;

    /// <summary>Calls <paramref name="onScale"/> with the current text scale and again on every change.</summary>
    internal static IDisposable Watch(Control control, Action<double> onScale) =>
        control.GetResourceObservable(Key).Subscribe(new Observer(onScale));

    private sealed class Observer : IObserver<object?> {
        private readonly Action<double> _onScale;

        public Observer(Action<double> onScale) => _onScale = onScale;

        public void OnNext(object? value) {
            if (value is double size)
                _onScale(ScaleOf(size));
        }

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }
}
