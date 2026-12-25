/// <summary>
/// Висит на игроке или NPC, пока он горит. Огонь каждый рисует у себя сам, а урон считает только хост.
/// Повторный поджог не складывается, а начинает горение заново.
/// </summary>
[Title( "Fire Victim" ), Category( "Weapon Pack" ), Icon( "local_fire_department" )]
public sealed class FireVictim : Component
{
	const float DamageInterval = 0.5f;

	float _damage;
	int _ticksLeft;
	GameObject _attacker;
	GameObject _weapon;
	GameObject _flames;

	TimeSince _damaged;

	protected override void OnAwake()
	{
		// У каждого свой, по сети и в сохранения он не идёт
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;
	}

	public void Ignite( GameObject firePrefab, float damagePerSecond, float seconds, GameObject attacker, GameObject weapon )
	{
		_damage = damagePerSecond * DamageInterval;
		_ticksLeft = (int)MathF.Round( seconds / DamageInterval );
		_attacker = attacker;
		_weapon = weapon;
		_damaged = 0;

		if ( !_flames.IsValid() )
			_flames = SpawnFlames( firePrefab );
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

	GameObject SpawnFlames( GameObject prefab )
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

		flames.Enabled = true;
		return flames;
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
