namespace WindowsBuddy.BuddyCapsule.Renderer;

public struct GardenKey(double time, double value, GardenEase ease)
{
	public double Time = time;

	public double Value = value;

	public GardenEase Ease = ease;
}
