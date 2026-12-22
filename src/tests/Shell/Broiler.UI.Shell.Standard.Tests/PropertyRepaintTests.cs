using System.Reflection;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.Graphics.Text;
using Broiler.UI.Window;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Whatever changes what a dialog shows has to ask for a repaint, and for a new layout where a size depends on it. So
/// after any property has changed, the next frame has to look like one that is drawn from scratch.
/// </summary>
[Collection(GlobalThemeCollection.Name)]
public sealed class PropertyRepaintTests
{
    private static readonly object[] Values =
    [
        BColor.FromArgb(0xFF, 0x12, 0x34, 0x56), BFontStyle.Default with { Size = 23 }, new BSize(300, 270), "A much longer text", string.Empty,
        new UiWindowIcon(new BImageHandle(new BResourceHandle(BResourceKind.Image, 7), new BSize(20, 20))),
    ];

    [Theory]
    [MemberData(nameof(DialogScene.Names), MemberType = typeof(DialogScene))]
    public void The_Next_Frame_After_A_Change_Looks_Like_One_Drawn_From_Scratch(string name)
    {
        var stale = new List<string>();
        using DialogScene unchanged = DialogScene.Show(name);
        foreach (PropertyInfo property in unchanged.Dialog.GetType().GetProperties().Where(property => property.SetMethod is { IsPublic: true }))
        {
            foreach (object value in OtherValues(property.PropertyType, property.GetValue(unchanged.Dialog)))
            {
                using DialogScene scene = DialogScene.Show(name);
                try
                {
                    property.SetValue(scene.Dialog, value);
                }
                catch (TargetInvocationException)
                {
                    continue; // The dialog does not take this value.
                }

                BRenderCommand[] next = scene.NextFrame();
                if (!next.SequenceEqual(scene.FrameFromScratch()))
                    stale.Add($"{property.Name} = {value}");
            }
        }

        Assert.Empty(stale);
    }

    [Theory]
    [MemberData(nameof(DialogScene.Names), MemberType = typeof(DialogScene))]
    public void The_Next_Frame_After_A_Theme_Change_Looks_Like_One_Drawn_From_Scratch(string name)
    {
        foreach (StandardThemeTokens theme in new[] { StandardThemeTokens.HighContrastDark, StandardThemeTokens.Light.WithTextScale(2) })
        {
            using DialogScene scene = DialogScene.Show(name);
            ((IStandardThemedControl)scene.Dialog).ApplyTheme(theme);
            BRenderCommand[] next = scene.NextFrame();
            Assert.Equal(scene.FrameFromScratch(), next);
        }
    }

    private static IEnumerable<object> OtherValues(Type type, object? current)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(bool))
            return [!(current is true)];
        if (type == typeof(double))
            return [(double)current! + 3, ((double)current / 2) + 1];
        if (type == typeof(int))
            return [(int)current! + 1];
        return type.IsEnum ? Enum.GetValues(type).Cast<object>().Where(value => !value.Equals(current)) : Values.Where(type.IsInstanceOfType);
    }
}
