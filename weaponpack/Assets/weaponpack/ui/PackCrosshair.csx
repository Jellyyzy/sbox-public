using Sandbox.UI;

/// <summary>
/// Прицел оружия пака: точка и кольцо, которое расширяется после выстрела.
/// Сделан панелью, потому что скрипты s&box не могут переопределить DrawCrosshair.
/// </summary>
public sealed class PackCrosshair : Panel
{
	Panel _ring;
	Panel _dot;

	public PackCrosshair()
	{
		Style.Position = PositionMode.Absolute;
		Style.PointerEvents = PointerEvents.None;

		_ring = AddChild<Panel>();
		_ring.Style.Position = PositionMode.Absolute;
		_ring.Style.BorderWidth = 2f;

		_dot = AddChild<Panel>();
		_dot.Style.Position = PositionMode.Absolute;
		SetCircle( _dot, 1.5f );
	}

	/// <param name="screenPosition">Точка прицеливания в пикселях экрана.</param>
	/// <param name="bloom">От 0 (спокоен) до 1 (сразу после выстрела).</param>
	/// <param name="color">Цвет прицела.</param>
	public void Show( Vector2 screenPosition, float bloom, Color color )
	{
		Style.Left = screenPosition.x * ScaleFromScreen;
		Style.Top = screenPosition.y * ScaleFromScreen;

		SetCircle( _ring, 12f + bloom * 20f );
		_ring.Style.BorderColor = color;
		_dot.Style.BackgroundColor = color;
	}

	static void SetCircle( Panel panel, float radius )
	{
		panel.Style.Left = -radius;
		panel.Style.Top = -radius;
		panel.Style.Width = radius * 2f;
		panel.Style.Height = radius * 2f;
		panel.Style.BorderTopLeftRadius = radius;
		panel.Style.BorderTopRightRadius = radius;
		panel.Style.BorderBottomLeftRadius = radius;
		panel.Style.BorderBottomRightRadius = radius;
	}
}
