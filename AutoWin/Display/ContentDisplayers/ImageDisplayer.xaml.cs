using AutoWin.DynType;
using System;
using System.Windows;

namespace AutoWin.Display;

public partial class ImageDisplayer : ContentDisplayer
{
    private ImageDisplayPreview preview;

    public ImageDisplayer()
    {
        InitializeComponent();
    }

    public override void Display()
    {
        DynHost host = this.MyFrame?.Host;
        this.preview = ImageDisplaySupport.CreatePreview(host?.Data);
        this.previewImage.Source = this.preview.Source;
        this.blockMetadata.Text = this.preview.Metadata;
        ApplyDisplaySize();
    }

    private void sliderDisplaySize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        ApplyDisplaySize();
    }

    private void ApplyDisplaySize()
    {
        if (this.previewImage is null || this.sliderDisplaySize is null)
        {
            return;
        }

        double size = this.sliderDisplaySize.Value;
        double ratio = this.preview is { Width: > 0, Height: > 0 }
            ? this.preview.Height / (double)this.preview.Width
            : 1;
        this.previewImage.Width = size;
        this.previewImage.Height = Math.Max(1, size * ratio);
        this.blockSize.Text = Math.Round(size) + " px";
    }
}
