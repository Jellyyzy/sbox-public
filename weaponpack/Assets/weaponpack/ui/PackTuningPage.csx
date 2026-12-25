using Sandbox.UI;

/// <summary>
/// Страница с ползунками: меню на Q, вкладка утилит, группа Weapon Pack. Показывает оружие пака, которое сейчас в руках.
/// </summary>
[Title( "Настройка оружия" ), Group( "Weapon Pack" ), Icon( "tune" ), Order( 100 )]
public sealed class PackTuningPage : UtilityPage, ICustomSettingsSheet
{
	// Пока ползунок тянут, отправляем хосту не чаще, чем раз в это время
	const float SendInterval = 0.1f;

	readonly Dictionary<string, SliderControl> _sliders = new();
	readonly Dictionary<string, float> _unsent = new();
	RealTimeSince _timeSinceSent;
	RealTimeSince _timeSinceEdited;

	PackWeapon _weapon;
	bool _canTune;
	bool _built;
	TextEntry _text;

	public PackTuningPage()
	{
		AddClass( "page" );
	}

	public override void Tick()
	{
		base.Tick();

		var weapon = Player.FindLocalPlayer()?.GetComponent<PlayerInventory>()?.ActiveWeapon as PackWeapon;
		var canTune = PackWeapon.CanTune( Connection.Local );
		if ( _built && weapon == _weapon && canTune == _canTune )
		{
			SendEdits();
			ShowCurrentValues();
			return;
		}

		_weapon = weapon;
		_canTune = canTune;
		_built = true;
		Rebuild();
	}

	void Rebuild()
	{
		DeleteChildren( true );
		_sliders.Clear();
		_unsent.Clear();

		if ( !_weapon.IsValid() )
		{
			AddNote( "Возьмите в руки оружие из Weapon Pack, и здесь появятся его ползунки." );
			return;
		}

		if ( !_canTune )
		{
			AddNote( "Менять значения может только хост или администратор сервера." );
			return;
		}

		AddNote( _weapon.DisplayName );

		var sheet = AddChild<UISheet>();
		sheet.Target = this;

		AddButton( "Показать значения текстом", "content_copy", ShowAsText );
		AddButton( "Сбросить", "refresh", ResetValues );
	}

	/// <summary>
	/// Строки с ползунками в том же виде, что и в обычных настройках Sandbox.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		if ( !_weapon.IsValid() ) return;

		// Без GroupBy: в скриптах s&box у групп LINQ недоступно свойство Key
		var groups = new Dictionary<string, Panel>();
		foreach ( var tunable in _weapon.GetAllTunables() )
		{
			if ( !groups.TryGetValue( tunable.Group, out var rows ) )
			{
				var section = body.AddChild<Panel>( "sheet-group" );
				section.AddChild<Panel>( "header" ).AddChild<Label>( "title" ).Text = tunable.Group;

				rows = section.AddChild<Panel>( "rows" );
				groups[tunable.Group] = rows;
			}

			AddSlider( rows, tunable );
		}
	}

	void AddSlider( Panel rows, PackTunable tunable )
	{
		var row = rows.AddChild<Panel>( "sheet-row" );
		row.AddChild<Label>( "label" ).Text = tunable.Title;

		var slider = row.AddChild<Panel>( "control" ).AddChild<SliderControl>( "property" );
		slider.Min = tunable.Min;
		slider.Max = tunable.Max;
		slider.Step = tunable.Step;
		slider.ShowTextEntry = true;
		slider.Value = tunable.Get();

		var id = tunable.Id;
		slider.OnValueChanged = value =>
		{
			_unsent[id] = value;
			_timeSinceEdited = 0;
		};

		_sliders[id] = slider;
	}

	void SendEdits()
	{
		if ( _unsent.Count == 0 || _timeSinceSent < SendInterval || !_weapon.IsValid() ) return;

		foreach ( var edit in _unsent.ToArray() )
			_weapon.RequestTune( edit.Key, edit.Value );

		_unsent.Clear();
		_timeSinceSent = 0;
	}

	/// <summary>
	/// Подтягивает значения, которые изменил кто-то другой, хост или кнопка сброса.
	/// Сразу после правки ждём, чтобы ползунок не прыгал назад, пока ответ хоста в пути.
	/// </summary>
	void ShowCurrentValues()
	{
		if ( _unsent.Count > 0 || _timeSinceEdited < 1f || !_weapon.IsValid() ) return;

		foreach ( var tunable in _weapon.GetAllTunables() )
		{
			if ( _sliders.TryGetValue( tunable.Id, out var slider ) && !slider.HasActive )
				slider.Value = tunable.Get();
		}
	}

	void ResetValues()
	{
		if ( _weapon.IsValid() ) _weapon.RequestResetTuning();
	}

	/// <summary>
	/// Выводит значения текстом, уже выделенным: остаётся нажать Ctrl+C. Сразу положить его
	/// в буфер обмена нельзя, у скриптов s&box нет к нему доступа. Копия текста пишется в консоль.
	/// </summary>
	void ShowAsText()
	{
		if ( !_weapon.IsValid() ) return;

		var lines = new List<string> { _weapon.DisplayName };
		foreach ( var tunable in _weapon.GetAllTunables() )
			lines.Add( $"{tunable.Group} / {tunable.Title}: {tunable.Get():0.##}" );

		var text = string.Join( "\n", lines );
		Log.Info( text );

		if ( !_text.IsValid() )
		{
			_text = AddChild<TextEntry>();
			_text.Multiline = true;
			_text.ReadOnly = true;
			_text.Style.FlexShrink = 0;
			_text.Style.MarginTop = 8f;
		}

		_text.Text = text;
		_text.Focus();
		_text.SelectAllInChildren();
	}

	void AddNote( string text )
	{
		var label = AddChild<Label>( "note" );
		label.Text = text;
	}

	void AddButton( string text, string icon, Action action )
	{
		var button = AddChild<UIButton>();
		button.Text = text;
		button.Icon = icon;
		button.AddEventListener( "onclick", action );
	}
}
