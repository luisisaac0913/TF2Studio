using System.Windows;
using HelixToolkit.SharpDX.Model.Scene;
using HelixToolkit.Wpf.SharpDX;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Vincula un SceneNode de HelixToolkit a SceneNodeGroupModel3D sin código en code-behind.
/// </summary>
public static class SceneNodeGroupBehavior
{
    public static readonly DependencyProperty SceneNodeProperty =
        DependencyProperty.RegisterAttached(
            "SceneNode",
            typeof(SceneNode),
            typeof(SceneNodeGroupBehavior),
            new PropertyMetadata(null, OnSceneNodeChanged));

    public static SceneNode? GetSceneNode(DependencyObject obj) =>
        (SceneNode?)obj.GetValue(SceneNodeProperty);

    public static void SetSceneNode(DependencyObject obj, SceneNode? value) =>
        obj.SetValue(SceneNodeProperty, value);

    private static void OnSceneNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not SceneNodeGroupModel3D group)
        {
            return;
        }

        group.Clear(true);
        if (e.NewValue is SceneNode node)
        {
            group.AddNode(node);
        }
    }
}

