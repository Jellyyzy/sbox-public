/// <summary>
/// Висит на игроке или NPC, пока на него действует туман: наносит урон, замедляет, а потом сковывает.
/// Появляется и исчезает сам. Он один на всех, поэтому несколько облаков не складываются.
/// </summary>
[Title( "Fog Victim" ), Category( "Weapon Pack" ), Icon( "slow_motion_video" )]
public sealed class FogVictim : Component
{
	// За сколько секунд вне тумана полностью возвращается подвижность
	const float RecoverTime = 2f;

	const float DamageInterval = 0.5f;

	float _damage;
	float _slowSpeed = 1f;
	float _bindTime = 5f;
	GameObject _attacker;
	GameObject _weapon;

	// 0 только вошёл в туман, 1 скован полностью
	float _binding;

	TimeSince _touched = 0;
	TimeSince _damaged = 0;

	PlayerController _player;
	float _walk, _run, _duck, _jump;

	MovementLayer _npc;
	float _npcWalk, _npcRun;

	bool InFog => _touched < 0.25f;

	protected override void OnAwake()
	{
		// У каждого свой, по сети и в сохранения он не идёт
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved;

		// Чужим игроком управляет его компьютер, там его и замедлят
		var player = GetComponent<PlayerController>();
		if ( player.IsValid() && !player.IsProxy )
		{
			_player = player;
			_walk = player.WalkSpeed;
			_run = player.RunSpeed;
			_duck = player.DuckedSpeed;
			_jump = player.JumpSpeed;
		}

		_npc = GetComponent<MovementLayer>();
		if ( _npc.IsValid() )
		{
			_npcWalk = _npc.WalkSpeed;
			_npcRun = _npc.RunSpeed;
		}
	}

	public void Touch( FogCloud cloud )
	{
		_touched = 0;
		_damage = cloud.Damage;
		_slowSpeed = cloud.SlowSpeed;
		_bindTime = cloud.BindTime;
		_attacker = cloud.Attacker;
		_weapon = cloud.Weapon;
	}

	protected override void OnFixedUpdate()
	{
		_binding += InFog ? Time.Delta / _bindTime : -Time.Delta / RecoverTime;
		_binding = Math.Clamp( _binding, 0f, 1f );

		if ( !InFog && _binding <= 0f )
		{
			Destroy();
			return;
		}

		SetSpeed( (1f - _binding) * (InFog ? _slowSpeed : 1f) );

		if ( Networking.IsHost && InFog && _damaged >= DamageInterval )
		{
			_damaged = 0;
			Hurt( _damage * DamageInterval );
		}
	}

	protected override void OnDisabled() => SetSpeed( 1f );

	void SetSpeed( float scale )
	{
		if ( _player.IsValid() )
		{
			_player.WalkSpeed = _walk * scale;
			_player.RunSpeed = _run * scale;
			_player.DuckedSpeed = _duck * scale;
			_player.JumpSpeed = _jump * scale;
		}

		if ( _npc.IsValid() )
		{
			_npc.WalkSpeed = _npcWalk * scale;
			_npc.RunSpeed = _npcRun * scale;

			// Скорость некоторых действий NPC задана отдельно, поэтому скованного ещё и останавливаем
			if ( scale <= 0f )
				GetComponent<NavigationLayer>()?.HoldMovement( 0.2f );
		}
	}

	void Hurt( float damage )
	{
		if ( damage <= 0f ) return;

		// Туман окружает со всех сторон, поэтому источник там же, где жертва
		GetComponent<Component.IDamageable>()?.OnDamage( new DamageInfo( damage, _attacker, _weapon )
		{
			Origin = WorldPosition,
			Position = WorldPosition
		} );
	}
}
