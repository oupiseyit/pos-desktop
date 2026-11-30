namespace PosDesktop.Forms;

/// <summary>A ComboBox item: shows <see cref="Text"/>, carries <see cref="Value"/>.</summary>
sealed record Choice<T>(string Text, T Value)
{
    public override string ToString() => Text;
}
