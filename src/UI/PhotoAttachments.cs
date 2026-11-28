using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WhaleChat
{
    // Only small previews are stored in chat history. Larger images live for one request.
    internal static class PhotoAttachments
    {
        internal static string[] Read(string[] paths)
        {
            if (paths == null || paths.Length < 1 || paths.Length > 2)
                throw new ArgumentException("每次可以选择一到两张照片。");
            return paths.Select(path => Encode(path,224,65)).ToArray();
        }
        internal static string[] ForVision(string[] paths)
        {
            return paths.Select(path => Encode(path,1600,85)).ToArray();
        }
        static string Encode(string path, int edge, int quality)
        {
            using (var input = File.OpenRead(path))
            {
                var decoder = BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if (!(decoder is JpegBitmapDecoder) && !(decoder is PngBitmapDecoder))
                    throw new InvalidDataException("请选择 JPEG 或 PNG 照片。");
                var frame = decoder.Frames[0];
                int width = frame.PixelWidth, height = frame.PixelHeight;
                if (width < 1 || height < 1 || (long)width * height > 160000000)
                    throw new InvalidDataException("照片尺寸超出可生成预览的范围。");
                input.Position = 0;
                var preview = new BitmapImage();
                preview.BeginInit(); preview.CacheOption = BitmapCacheOption.OnLoad;
                if (width >= height) preview.DecodePixelWidth = Math.Min(edge,width);
                else preview.DecodePixelHeight = Math.Min(edge,height);
                preview.StreamSource = input; preview.EndInit(); preview.Freeze();
                var encoder = new JpegBitmapEncoder { QualityLevel = quality };
                encoder.Frames.Add(BitmapFrame.Create(preview));
                using (var output = new MemoryStream())
                {
                    encoder.Save(output);
                    return Convert.ToBase64String(output.ToArray());
                }
            }
        }
        internal static void Show(WrapPanel panel, string[] previews, int size,string storePath=null)
        {
            panel.Children.Clear();
            if (previews == null) return;
            foreach (var value in previews.Take(2))
            {
                if (string.IsNullOrEmpty(value) || value.Length > 100000) continue;
                try
                {
                    using (var stream = new MemoryStream(MediaStore.Bytes(value,storePath)))
                    {
                        var image = new BitmapImage();
                        image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                        image.StreamSource = stream; image.DecodePixelWidth = size; image.EndInit(); image.Freeze();
                        panel.Children.Add(new Image { Source=image, Width=size, Height=size,
                            Stretch=Stretch.Uniform, Margin=new Thickness(2) });
                    }
                }
                catch (FormatException) { }
                catch (NotSupportedException) { }
                catch (IOException) { }
            }
        }
    }
}
