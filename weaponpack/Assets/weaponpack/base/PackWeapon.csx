/// <summary>
/// Общая база оружия пака. Стрельбу, перезарядку, отдачу, прицеливание и сеть делает сам Sandbox,
/// а база добавляет модули (PackModule) и настройку ползунками прямо в игре.
/// Для оружия без особой логики отдельный скрипт не нужен: хватит этого компонента и модулей на префабе.
/// Служебные методы здесь public, а не private: иначе скрипты s&box не находят их у оружия-наследника.
/// </summary>
[Title( "Pack Weapon" ), Category( "Weapon Pack" ), Icon( "construction" )]
public class PackWeapon : IronSightsWeapon
{
	/// <summary>
	/// Уникальное имя оружия латиницей. Под ним сохраняются значения ползунков.
	/// </summary>
	[Property] public string WeaponId { get; set; } = "";

	/// <summary>
	/// Оставляют ли пули искры и дырки. Выключите для оружия, которое стреляет не пулями.
	/// </summary>
	[Property] public bool BulletMarks { get; set; } = true;

	/// <summary>
	/// Текущие значения всех ползунков. Меняет только хост, остальные игроки получают их по сети.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Tuning { get; set; } = "";

	// Что из Tuning уже применено. [Change] в скриптах не работает, поэтому сверяем сами в OnUpdate.
	string _appliedTuning = "";

	// Значения из префаба, к ним возвращает кнопка сброса. Нужны только хосту.
	Dictionary<string, float> _defaults;

	// Файл в папке данных Sandbox на компьютере хоста, поэтому значения переживают перезапуск игры
	const string SaveFolder = "weaponpack";
	protected string SavePath => $"{SaveFolder}/{WeaponId}.json";

	protected override void OnStart()
	{
		base.OnStart();

		if ( Networking.IsHost )
		{
			_defaults = ReadTunables();

			var saved = LoadSaved();
			if ( saved.Count > 0 )
				Tuning = Json.Serialize( Merge( _defaults, saved ) );
		}

		ApplyTuning();
	}

	//
	// Модули
	//

	/// <summary>
	/// Вызывается у всех игроков для каждой пули. О попаданиях модулям сообщает только хост,
	/// чтобы взрывы и урон не задваивались.
	/// </summary>
	protected override void OnShootEffects( ShotEffect shot )
	{
		// Следы движок рисует только при попадании, поэтому без следов сообщаем ему о промахе
		base.OnShootEffects( BulletMarks ? shot : shot with { Hit = false } );

		if ( !IsReachable( shot.HitPosition ) ) return;

		var modules = GetComponents<PackModule>().ToArray();

		if ( !shot.NoEvents )
		{
			var direction = GetShotDirection( shot );
			var muzzle = GetClearMuzzle();
			foreach ( var module in modules )
				module.OnShot( this, muzzle, direction );
		}

		if ( !Networking.IsHost || !shot.Hit ) return;

		foreach ( var module in modules )
			module.OnBulletHit( this, shot.HitPosition, shot.Normal, shot.HitObject );
	}

	/// <summary>
	/// Точка на конце ствола. Если стрелок упёрся стволом в стену, то точка перед стеной.
	/// </summary>
	public Vector3 GetClearMuzzle()
	{
		var muzzle = GetMuzzleTransform().Position;
		if ( !HasOwner ) return muzzle;

		var trace = Scene.Trace.Ray( Owner.EyeTransform.Position, muzzle )
			.IgnoreGameObjectHierarchy( Owner.GameObject )
			.WithoutTags( "trigger", "playerclip" )
			.Radius( 4f )
			.Run();

		return trace.EndPosition;
	}

	/// <summary>
	/// Точку попадания присылает стрелявший, поэтому хост проверяет, что оружие могло туда достать.
	/// </summary>
	public bool IsReachable( Vector3 position )
	{
		if ( position.IsNaN || position.IsInfinity ) return false;
		return position.Distance( WorldPosition ) <= Ballistics.Range + 512f;
	}

	/// <summary>
	/// Кому засчитывать урон от модулей: игроку с оружием в руках или тому, кто им управляет.
	/// </summary>
	public GameObject GetAttacker() => Attacker;

	//
	// Ползунки
	//

	/// <summary>
	/// Все ползунки этого оружия: общие и от модулей.
	/// </summary>
	public List<PackTunable> GetAllTunables()
	{
		var list = GetTunables();
		foreach ( var module in GetComponents<PackModule>( true ) )
			list.AddRange( module.GetTunables() );

		return list;
	}

	protected virtual List<PackTunable> GetTunables()
	{
		var list = new List<PackTunable>
		{
			new( "damage", "Стрельба", "Урон пули", 0f, 200f, 1f,
				() => Ballistics.Damage, v => Ballistics = Ballistics with { Damage = v } ),
			new( "delay", "Стрельба", "Пауза между выстрелами, сек", 0.05f, 2f, 0.05f,
				() => PrimaryDelay, v => PrimaryDelay = v ),
			new( "spread", "Стрельба", "Разброс, градусы", 0f, 15f, 0.25f,
				() => Ballistics.SpreadBase.x, v => Ballistics = Ballistics with { SpreadBase = new Vector2( v, v ) } ),
			new( "recoil", "Стрельба", "Отдача, градусы", 0f, 15f, 0.25f,
				() => -RecoilPitch.x, v => RecoilPitch = new Vector2( -v, -v * 0.5f ) ),
		};

		// Без патронов магазин и перезарядка ни на что не влияют
		if ( UsesAmmo )
		{
			list.Add( new( "clip", "Магазин", "Патронов в магазине", 1f, 100f, 1f,
				() => ClipMaxSize, v => ClipMaxSize = (int)MathF.Round( v ) ) );
			list.Add( new( "reload", "Магазин", "Перезарядка, сек", 0.1f, 5f, 0.1f,
				() => ReloadTime, v => ReloadTime = v ) );
		}

		return list;
	}

	/// <summary>
	/// Крутить ползунки может хост и администраторы сервера.
	/// </summary>
	public static bool CanTune( Connection connection ) => Permissions.Has( connection, Permissions.Admin );

	/// <summary>
	/// Просит хост поменять одно значение. Оно применится ко всему такому же оружию на сервере.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RequestTune( string id, float value )
	{
		if ( !CanTune( Rpc.Caller ) || !float.IsFinite( value ) ) return;

		var tunable = GetAllTunables().FirstOrDefault( x => x.Id == id );
		if ( tunable is null ) return;

		var values = ReadTunables();
		values[id] = Math.Clamp( value, tunable.Min, tunable.Max );

		SaveAndShare( values );
	}

	/// <summary>
	/// Просит хост вернуть значения из префаба.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RequestResetTuning()
	{
		if ( !CanTune( Rpc.Caller ) || _defaults is null ) return;

		SaveAndShare( _defaults, true );
	}

	public void SaveAndShare( Dictionary<string, float> values, bool reset = false )
	{
		var json = Json.Serialize( values );

		FileSystem.Data.CreateDirectory( SaveFolder );
		if ( !reset )
			FileSystem.Data.WriteAllText( SavePath, json );
		else if ( FileSystem.Data.FileExists( SavePath ) )
			FileSystem.Data.DeleteFile( SavePath );

		// Убранное за спину оружие выключено, поэтому ищем и среди выключенных
		foreach ( var weapon in Scene.GetComponentsInChildren<PackWeapon>( true ).ToArray() )
		{
			if ( weapon.WeaponId != WeaponId ) continue;

			weapon.Tuning = json;
			weapon.ApplyTuning();
		}
	}

	public Dictionary<string, float> LoadSaved()
	{
		if ( !FileSystem.Data.FileExists( SavePath ) ) return new();

		try
		{
			return Json.Deserialize<Dictionary<string, float>>( FileSystem.Data.ReadAllText( SavePath ) ) ?? new();
		}
		catch ( Exception e )
		{
			Log.Warning( $"Weapon Pack: не удалось прочитать {SavePath}, беру значения из префаба. {e.Message}" );
			return new();
		}
	}

	public Dictionary<string, float> ReadTunables() => GetAllTunables().ToDictionary( x => x.Id, x => x.Get() );

	public static Dictionary<string, float> Merge( Dictionary<string, float> defaults, Dictionary<string, float> saved )
	{
		var result = new Dictionary<string, float>( defaults );
		foreach ( var pair in saved )
		{
			// Ползунок могли убрать из скрипта с прошлого раза
			if ( result.ContainsKey( pair.Key ) ) result[pair.Key] = pair.Value;
		}

		return result;
	}

	public void ApplyTuning()
	{
		if ( Tuning == _appliedTuning ) return;
		_appliedTuning = Tuning;
		if ( string.IsNullOrEmpty( Tuning ) ) return;

		var values = Json.Deserialize<Dictionary<string, float>>( Tuning );
		if ( values is null ) return;

		foreach ( var tunable in GetAllTunables() )
		{
			if ( values.TryGetValue( tunable.Id, out var value ) )
				tunable.Set( Math.Clamp( value, tunable.Min, tunable.Max ) );
		}
	}

	//
	// Прицел
	//

	PackCrosshair _crosshair;

	protected override void OnUpdate()
	{
		base.OnUpdate();
		ApplyTuning();
		UpdateCrosshair();
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		RemoveCrosshair();
	}

	public void UpdateCrosshair()
	{
		var camera = Scene.Camera;
		var visible = !IsProxy && HasOwner && Owner.IsLocalPlayer && !IsAiming && camera.IsValid() && Hud.IsVisible( HudElement.Crosshair );
		if ( !visible )
		{
			RemoveCrosshair();
			return;
		}

		if ( !_crosshair.IsValid() )
		{
			var screen = Scene.Get<HudLayer>()?.GetComponentInParent<ScreenPanel>()?.GetPanel();
			if ( !screen.IsValid() ) return;

			_crosshair = screen.AddChild<PackCrosshair>();
		}

		var canShoot = HasPrimaryAmmo() && !IsReloading && NextPrimaryFire <= 0;
		_crosshair.Show( GetAimPoint( camera ), SpreadBloom, canShoot ? CrosshairCanShoot : CrosshairNoShoot );
	}

	/// <summary>
	/// От первого лица это центр экрана, от третьего точка, куда на самом деле смотрит игрок.
	/// </summary>
	public Vector2 GetAimPoint( CameraComponent camera )
	{
		if ( !Owner.Controller.IsValid() || !Owner.Controller.ThirdPerson )
			return Screen.Size * 0.5f;

		var trace = Scene.Trace.Ray( AimRay, 4096f ).IgnoreGameObjectHierarchy( Owner.GameObject ).Run();
		return camera.PointToScreenPixels( trace.EndPosition );
	}

	public void RemoveCrosshair()
	{
		_crosshair?.Delete( true );
		_crosshair = null;
	}
}
