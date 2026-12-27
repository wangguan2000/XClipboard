using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Inspect live inherited values, including generated content inside templates.
internal static class TextChecks
{
    internal static void Mode(DependencyObject node, string context)
    {
        // Check the actual glyph-bearing elements, including labels that
        // ContentPresenter creates. Runs inherit rendering from the TextBlock.
        bool explicitHint=node is TextBox || node is TextBlock;
        if(TextOptions.GetTextFormattingMode(node)!=TextFormattingMode.Ideal ||
           TextOptions.GetTextRenderingMode(node)!=TextRenderingMode.Grayscale ||
           (explicitHint && TextOptions.GetTextHintingMode(node)!=TextHintingMode.Fixed))
            throw new InvalidOperationException(context+" / "+node.GetType().Name+" / "+
                TextOptions.GetTextFormattingMode(node)+" / "+TextOptions.GetTextRenderingMode(node)+
                " / "+TextOptions.GetTextHintingMode(node));
    }

    static int Inspect(DependencyObject node, string context)
    {
        int count=0;
        if(node is TextBlock || node is TextBox || node.GetType().Name=="TextBoxView"){
            var element=node as FrameworkElement;
            Mode(node,context+(element==null?"":" / "+element.Name)+(node is TextBlock?" / "+((TextBlock)node).Text:""));
            if(node is TextBlock || node is TextBox)count++;
        }
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            count+=Inspect(VisualTreeHelper.GetChild(node,i),context);
        return count;
    }

    internal static void Tree(DependencyObject root, string context)
    {
        // On layered surfaces a grayscale override on the entire window can
        // soften text at 150%. Apply it to the text elements instead.
        if(root is FrameworkElement && !(root is TextBlock) && !(root is TextBox) &&
           TextOptions.GetTextRenderingMode(root)!=TextRenderingMode.Auto)
            throw new Exception("Unexpected container rendering mode in "+context);
        if(Inspect(root,context)==0)throw new Exception("No text found in "+context);
    }
}
