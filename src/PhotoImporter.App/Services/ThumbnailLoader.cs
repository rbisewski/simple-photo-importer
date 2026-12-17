using System.Threading.Channels;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using PhotoImporter.App.ViewModels;
using PhotoImporter.Core;

namespace PhotoImporter.App.Services;

/// <summary>
/// Loads device thumbnails one at a time, in request order, on the UI thread's context
/// (BitmapImage must be created there). Stopped before importing so copies get the device to themselves.
/// </summary>
internal sealed class ThumbnailLoader(IPhotoDevice device) : IDisposable
{
    private const int DecodeWidth = 192;

    private readonly Channel<ItemViewModel> _queue = Channel.CreateUnbounded<ItemViewModel>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;

    public void Request(ItemViewModel item)
    {
        if (item.ThumbnailRequested) return;
        item.ThumbnailRequested = true;
        _queue.Writer.TryWrite(item);
        _loop ??= RunAsync();
    }

    public void Stop()
    {
        _queue.Writer.TryComplete();
        _stop.Cancel();
    }

    public void Dispose()
    {
        Stop();
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (var item in _queue.Reader.ReadAllAsync(_stop.Token))
            {
                // Thumbnails are cosmetic: one failure keeps its placeholder and the loop goes on.
                try
                {
                    var bytes = await device.GetThumbnailAsync(item.Item, _stop.Token);
                    if (bytes is not null) item.Thumbnail = await DecodeAsync(bytes);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    AppLog.Error($"Thumbnail failed for {item.Item.SourcePath}.", ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task<ImageSource?> DecodeAsync(byte[] bytes)
    {
        var bitmap = new BitmapImage { DecodePixelWidth = DecodeWidth };
        try
        {
            using var stream = new MemoryStream(bytes).AsRandomAccessStream();
            await bitmap.SetSourceAsync(stream);
            return bitmap;
        }
        catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.COMException)
        {
            // Undecodable thumbnail (e.g. HEIC without the codec): keep the placeholder.
            return null;
        }
    }
}
