/// <summary>
/// Одно число оружия, которое можно крутить ползунком во время игры.
/// </summary>
public sealed class PackTunable
{
	/// <summary>Имя для сохранения и сети. Не меняйте его, если значения уже подобраны.</summary>
	public string Id { get; set; }

	/// <summary>Подпись возле ползунка.</summary>
	public string Title { get; set; }

	/// <summary>Заголовок, под которым стоит ползунок.</summary>
	public string Group { get; set; }

	public float Min { get; set; }
	public float Max { get; set; }
	public float Step { get; set; }

	public Func<float> Get { get; set; }
	public Action<float> Set { get; set; }

	public PackTunable( string id, string group, string title, float min, float max, float step, Func<float> get, Action<float> set )
	{
		Id = id;
		Group = group;
		Title = title;
		Min = min;
		Max = max;
		Step = step;
		Get = get;
		Set = set;
	}
}
