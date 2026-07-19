using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows.Media.Imaging;
using AutoWin.DynType;
using Drawing = System.Drawing;

namespace AutoWin.Display.Support.Demos;

[Serializable]
public enum DemoGreetingTone
{
    Friendly,
    Formal,
    Brief
}

[Serializable]
[DisplayTypeDyn]
public class DemoPerson
{
    [PeerAccessibleDyn]
    [DisplayMemberDyn(DisplayOrder = 0)]
    public string FirstName { get; set; } = "Ada";

    [DisplayMemberDyn(DisplayOrder = 1)]
    public string LastName { get; set; } = "Lovelace";

    [DisplayMemberDyn(DisplayOrder = 2)]
    public int Age { get; set; } = 36;

    [DisplayMemberDyn(DisplayOrder = 3)]
    public string City { get; set; } = "London";

    [DisplayMemberDyn(DisplayOrder = 4)]
    public virtual string Role => "Person";

    [DisplayMemberDyn(DisplayOrder = 5)]
    public string PhotoPath = "";

    [DisplayMemberDyn(DisplayOrder = 6)]
    public BitmapImage Photo => DemoPhotoFiles.Load(this.PhotoPath);

    [PeerAccessibleDyn]
    public string FullName => this.FirstName + " " + this.LastName;

    [SelectMemberActionDyn(nameof(CityChoices))]
    public string PreferredCity { get; set; } = "Columbus";

    [DisplayMemberDyn(NotDisplayed = true)]
    public List<string> CityChoices { get; } = ["Columbus", "Dublin", "Plain City", "New Albany"];

    [PeerAccessibleDyn]
    [InlineActionDyn(DisplayName = "Introduce", ToolTip = "Return a short description for this person.")]
    public virtual string Introduce()
    {
        return $"{this.FullName} is a {this.Role.ToLower(CultureInfo.InvariantCulture)} in {this.City}.";
    }

    [PeerAccessibleDyn]
    [InlineActionDyn(DisplayName = "Public Greeting", ToolTip = "Return a short peer-accessible greeting.")]
    public string PublicGreeting()
    {
        return "Hello " + this.FirstName + ".";
    }

    [PeerAccessibleDyn]
    [InlineActionDyn(DisplayName = "Format Greeting", ToolTip = "Return a peer-accessible greeting with a caller supplied prefix.")]
    public string FormatGreeting(string prefix)
    {
        return (prefix ?? "Hello") + ", " + this.FullName + ".";
    }

    [PeerAccessibleDyn]
    [InlineActionDyn(DisplayName = "Tone Greeting", ToolTip = "Return a greeting selected by an enum parameter.")]
    public string FormatGreetingByTone(DemoGreetingTone tone)
    {
        return tone switch
        {
            DemoGreetingTone.Formal => "Good day, " + this.FullName + ".",
            DemoGreetingTone.Brief => this.FirstName,
            _ => "Hello, " + this.FullName + "."
        };
    }

    public override string ToString()
    {
        return $"{this.FullName} ({this.Role})";
    }
}

[Serializable]
[DisplayTypeDyn]
public class DemoPainter : DemoPerson
{
    [DisplayMemberDyn(DisplayOrder = 7)]
    public string FavoriteMedium { get; set; } = "Watercolor";

    [DisplayMemberDyn(DisplayOrder = 8)]
    public int PaintingsCompleted { get; set; } = 14;

    public override string Role => "Painter";

    [InlineActionDyn(DisplayName = "Paint")]
    public string Paint()
    {
        this.PaintingsCompleted++;
        return $"{this.FullName} finished a {this.FavoriteMedium} painting.";
    }

    public override string Introduce()
    {
        return base.Introduce() + $" Favorite medium: {this.FavoriteMedium}.";
    }
}

[Serializable]
[DisplayTypeDyn]
public class DemoWorker : DemoPerson
{
    [DisplayMemberDyn(DisplayOrder = 7)]
    public string Department { get; set; } = "Operations";

    [DisplayMemberDyn(DisplayOrder = 8)]
    public int OpenTasks { get; set; } = 3;

    public override string Role => "Worker";

    [RunMemberActionDyn(nameof(CompleteTask), DisplayName = "Complete Task", UpdateParentHost = true)]
    public int CompletedTasks { get; set; }

    public void CompleteTask()
    {
        if (this.OpenTasks > 0)
        {
            this.OpenTasks--;
            this.CompletedTasks++;
        }
    }

    [InlineActionDyn(DisplayName = "Work Summary")]
    public string WorkSummary()
    {
        return $"{this.FullName}: {this.OpenTasks} open, {this.CompletedTasks} completed.";
    }
}

public static class DemoPersonSamples
{
    public static List<DemoPerson> CreatePeople()
    {
        return new()
        {
            new DemoPerson { FirstName = "Ada", LastName = "Lovelace", Age = 36, City = "London", PhotoPath = DemoPhotoFiles.Create("Ada Lovelace", Drawing.Color.FromArgb(67, 99, 166)) },
            new DemoPainter { FirstName = "Frida", LastName = "Kahlo", Age = 47, City = "Coyoacan", FavoriteMedium = "Oil", PaintingsCompleted = 143, PhotoPath = DemoPhotoFiles.Create("Frida Kahlo", Drawing.Color.FromArgb(168, 69, 74)) },
            new DemoWorker { FirstName = "Grace", LastName = "Hopper", Age = 85, City = "Arlington", Department = "Compiler Lab", OpenTasks = 2, PhotoPath = DemoPhotoFiles.Create("Grace Hopper", Drawing.Color.FromArgb(54, 125, 105)) },
            new DemoPainter { FirstName = "Alma", LastName = "Thomas", Age = 86, City = "Washington", FavoriteMedium = "Acrylic", PaintingsCompleted = 88, PhotoPath = DemoPhotoFiles.Create("Alma Thomas", Drawing.Color.FromArgb(158, 88, 146)) },
            new DemoWorker { FirstName = "Katherine", LastName = "Johnson", Age = 101, City = "Hampton", Department = "Flight Dynamics", OpenTasks = 1, PhotoPath = DemoPhotoFiles.Create("Katherine Johnson", Drawing.Color.FromArgb(177, 112, 48)) },
        };
    }

    public static Dictionary<string, DemoPerson> CreatePeopleByKey()
    {
        return CreatePeople().ToDictionary(person => person.Role + ":" + person.LastName);
    }
}

internal static class DemoPhotoFiles
{
    private static readonly object SyncRoot = new();

    public static string Create(string personName, Drawing.Color background)
    {
        string directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AutoWin",
            "DemoPhotos");
        string fileName = string.Concat(personName.Where(char.IsLetterOrDigit)) + ".png";
        string path = Path.Combine(directory, fileName);

        lock (SyncRoot)
        {
            Directory.CreateDirectory(directory);
            if (!File.Exists(path))
            {
                using Drawing.Bitmap bitmap = new(240, 240);
                using Drawing.Graphics graphics = Drawing.Graphics.FromImage(bitmap);
                graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.Clear(background);

                string initials = string.Concat(personName
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Take(2)
                    .Select(part => char.ToUpperInvariant(part[0])));
                using Drawing.Font font = new("Segoe UI", 72, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
                using Drawing.Brush brush = new Drawing.SolidBrush(Drawing.Color.White);
                Drawing.SizeF size = graphics.MeasureString(initials, font);
                graphics.DrawString(initials, font, brush, (bitmap.Width - size.Width) / 2, (bitmap.Height - size.Height) / 2);
                bitmap.Save(path, Drawing.Imaging.ImageFormat.Png);
            }
        }

        return path;
    }

    public static BitmapImage Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        using FileStream stream = File.OpenRead(path);
        BitmapImage bitmap = new();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
