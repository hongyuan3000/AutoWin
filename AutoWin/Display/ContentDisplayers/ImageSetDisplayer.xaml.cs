using AutoWin.DynType;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace AutoWin.Display;

public partial class ImageSetDisplayer : ContentDisplayer
{
    private ImageSet value;

    public ImageSetDisplayer()
    {
        InitializeComponent();
    }

    public override void Display()
    {
        DynHost host = this.MyFrame?.Host;
        this.value = host?.Data as ImageSet;
        this.comboVariants.ItemsSource = this.value?.Variants ?? [];
        this.comboVariants.SelectedItem = this.value?.GetVariant(this.value.PreferredLabel)
            ?? this.value?.Variants.FirstOrDefault();
        DisplaySelectedVariant();
    }

    private void comboVariants_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        DisplaySelectedVariant();
    }

    private void sliderDisplaySize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        ApplyDisplaySize();
    }

    private void DisplaySelectedVariant()
    {
        ImageVariant variant = this.comboVariants?.SelectedItem as ImageVariant;
        this.previewImage.Source = ImageDisplaySupport.Decode(variant?.Image);
        this.blockMetadata.Text = variant is null
            ? this.value?.ToString() ?? "No image set"
            : variant.Label + (string.Equals(variant.Label, this.value?.PreferredLabel, StringComparison.OrdinalIgnoreCase)
                ? " (preferred)"
                : "") + Environment.NewLine + variant.Image;
        ApplyDisplaySize();
    }

    private void ApplyDisplaySize()
    {
        if (this.previewImage is null || this.sliderDisplaySize is null)
        {
            return;
        }

        ImageValue image = (this.comboVariants?.SelectedItem as ImageVariant)?.Image;
        double size = this.sliderDisplaySize.Value;
        double ratio = image is { Width: > 0, Height: > 0 } ? image.Height / (double)image.Width : 1;
        this.previewImage.Width = size;
        this.previewImage.Height = Math.Max(1, size * ratio);
        this.blockSize.Text = Math.Round(size) + " px";
    }
}
