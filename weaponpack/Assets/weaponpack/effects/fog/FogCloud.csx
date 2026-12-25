/// <summary>
/// Всё облако одной туманной пушки. Следит, кто стоит в тумане, и вешает на него FogVictim.
/// Облако у каждого игрока своё, поэтому хост считает урон, а каждый игрок замедляет сам себя.
/// </summary>
[Title( "Fog Cloud" ), Category( "Weapon Pack" ), Icon( "cloud" )]
public sealed class FogCloud : Component
{
	// Настройки и стрелок. Их перед каждым выстрелом обновляет FogModule.
	public float Damage { get; set; }
	public float SlowSpeed { get; set; } = 1f;
	public float BindTime { get; set; } = 5f;
	public GameObject Attacker { get; set; }
	public GameObject Weapon { get; set; }

	// Почти растаявший клуб уже безвреден
	const float HarmlessAlpha = 0.25f;

	// Края картинки прозрачные, поэтому туман считаем немного меньше её размера
	const float SolidPart = 0.6f;

	const float BodyHeight = 60f;
	const float CheckInterval = 0.1f;

	TimeSince _checked;

	protected override void OnFixedUpdate()
	{
		if ( _checked < CheckInterval ) return;
		_checked = 0;

		var effect = GetComponent<ParticleEffect>();
		if ( !effect.IsValid() ) return;

		foreach ( var player in Scene.GetAll<PlayerController>().ToArray() )
		{
			if ( Networking.IsHost || !player.IsProxy )
				Check( effect, player.GameObject );
		}

		if ( !Networking.IsHost ) return;

		foreach ( var npc in Scene.GetAll<BaseNpc>().ToArray() )
			Check( effect, npc.GameObject );
	}

	void Check( ParticleEffect effect, GameObject target )
	{
		if ( Contains( effect, target.WorldPosition ) )
			target.GetOrAddComponent<FogVictim>().Touch( this );
	}

	static bool Contains( ParticleEffect effect, Vector3 feet )
	{
		foreach ( var puff in effect.Particles )
		{
			if ( puff.Alpha < HarmlessAlpha ) continue;

			var offset = puff.Position - feet;
			var height = puff.Size.y * SolidPart;
			if ( offset.z < -height || offset.z > BodyHeight + height ) continue;

			if ( offset.WithZ( 0 ).Length < puff.Size.x * SolidPart ) return true;
		}

		return false;
	}
}
