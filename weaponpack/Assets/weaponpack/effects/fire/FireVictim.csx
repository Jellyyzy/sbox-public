/// <summary>
/// Висит на игроке или NPC, пока он горит. Огонь каждый рисует у себя сам, а урон считает только хост.
/// Повторный поджог не складывается, а начинает горение заново.
/// </summary>
[Title( "Fire Victim" ), Category( "Weapon Pack" ), Icon( "local_fire_department" )]
public sealed class FireVictim : Component
{
	const float DamageInterval = 0.5f;

	/// <summary>Цвет, при котором огонь выглядит так, как его нарисовали в игре.</summary>
	public const float NormalHue = 30f;

	float _damage;
	int _ticksLeft;
	GameObject _attacker;
	GameObject _weapon;
	GameObject _flames;
	float _hue;

	TimeSince _damaged;

	protected override void OnAwake()
	{
		// У каждого свой, по сети и в сохранения он не идёт
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
	}

	public void Ignite( GameObject firePrefab, float damagePerSecond, float seconds, float hue, GameObject attacker, GameObject weapon )
	{
		_damage = damagePerSecond * DamageInterval;
		_ticksLeft = (int)MathF.Round( seconds / DamageInterval );
		_attacker = attacker;
		_weapon = weapon;
		_damaged = 0;

		// Уже горящий огонь заменяем, только если с тех пор поменяли цвет
		if ( _flames.IsValid() && _hue != hue )
		{
			_flames.Destroy();
			_flames = null;
		}

		if ( !_flames.IsValid() )
			_flames = SpawnFlames( firePrefab, hue );

		_hue = hue;
	}

	protected override void OnFixedUpdate()
	{
		if ( _damaged < DamageInterval ) return;
		_damaged = 0;
		_ticksLeft--;

		if ( Networking.IsHost )
			Hurt();

		if ( _ticksLeft <= 0 )
			Destroy();
	}

	protected override void OnDisabled()
	{
		if ( _flames.IsValid() )
			_flames.Destroy();
	}

	GameObject SpawnFlames( GameObject prefab, float hue )
	{
		if ( !prefab.IsValid() ) return null;

		var flames = prefab.Clone( new CloneConfig { Parent = GameObject, Transform = global::Transform.Zero, StartEnabled = false } );
		flames.Flags |= GameObjectFlags.NotSaved;
		flames.NetworkMode = NetworkMode.Never;

		// У огня из игры свой урон, и он ничей. Наш урон должен засчитываться стрелку.
		foreach ( var fire in flames.GetComponentsInChildren<FireDamage>( true ).ToArray() )
			fire.Enabled = false;

		foreach ( var emitter in flames.GetComponentsInChildren<ParticleModelEmitter>( true ).ToArray() )
			emitter.Target = GameObject;

		if ( hue != NormalHue )
			Recolor( flames, hue - NormalHue );

		flames.Enabled = true;
		return flames;
	}

	static void Recolor( GameObject flames, float shift )
	{
		foreach ( var effect in flames.GetComponentsInChildren<ParticleEffect>( true ).ToArray() )
		{
			effect.Tint = Shift( effect.Tint, shift );
			effect.Gradient = Shift( effect.Gradient, shift );
		}

		// Свет, который огонь бросает вокруг
		foreach ( var light in flames.GetComponentsInChildren<ParticleLightRenderer>( true ).ToArray() )
			light.LightColor = Shift( light.LightColor, shift );
	}

	static ParticleGradient Shift( ParticleGradient gradient, float shift )
	{
		gradient.ConstantA = Shift( gradient.ConstantA, shift );
		gradient.ConstantB = Shift( gradient.ConstantB, shift );
		return gradient;
	}

	static Color Shift( Color color, float shift )
	{
		var hsv = color.ToHsv();

		// У дыма цвета нет, он остаётся серым
		if ( hsv.Saturation < 0.01f ) return color;

		// Чем дальше от обычного цвета, тем он чище, иначе рыжий оттенок картинки огня его замутит
		var pure = Math.Clamp( MathF.Abs( shift ) / 60f, 0f, 1f );
		return hsv.WithHue( (hsv.Hue + shift + 360f) % 360f ).WithSaturation( MathX.Lerp( hsv.Saturation, 1f, pure ) );
	}

	void Hurt()
	{
		if ( _damage <= 0f ) return;

		var damage = new DamageInfo( _damage, _attacker, _weapon )
		{
			Origin = WorldPosition,
			Position = WorldPosition
		};
		damage.Tags.Add( "fire" );
		damage.Tags.Add( "burn" );

		GetComponent<Component.IDamageable>()?.OnDamage( damage );
	}
}
