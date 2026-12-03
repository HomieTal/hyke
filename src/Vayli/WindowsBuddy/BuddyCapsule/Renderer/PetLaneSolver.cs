using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace WindowsBuddy.BuddyCapsule.Renderer;

public static class PetLaneSolver
{
	public static Rect Solve(Geometry shape, IList<Rect> occupied, double gap)
	{
		Rect bounds = shape.Bounds;
		if (bounds.IsEmpty || bounds.Width < 10.0 || bounds.Height < 12.0)
		{
			return Rect.Empty;
		}
		bounds.Inflate(-2.0, -2.0);
		List<double> list = new List<double>();
		list.Add(bounds.Top);
		list.Add(bounds.Bottom);
		List<double> list2 = list;
		foreach (Rect item in occupied)
		{
			double num = item.Top - gap;
			double num2 = item.Bottom + gap;
			if (num > bounds.Top && num < bounds.Bottom)
			{
				list2.Add(num);
			}
			if (num2 > bounds.Top && num2 < bounds.Bottom)
			{
				list2.Add(num2);
			}
		}
		list2 = (from v in list2.Distinct()
			orderby v
			select v).ToList();
		Rect best = Rect.Empty;
		double num3 = Math.Min(18.0, bounds.Height);
		for (int num4 = 0; num4 < list2.Count - 1; num4++)
		{
			for (int num5 = num4 + 1; num5 < list2.Count; num5++)
			{
				double num6 = list2[num4];
				double num7 = list2[num5] - num6;
				if (num7 < num3)
				{
					continue;
				}
				double num8 = bounds.Left;
				double num9 = bounds.Left + bounds.Width / 2.0;
				for (int num10 = 0; num10 < 12; num10++)
				{
					double num11 = (num8 + num9) / 2.0;
					RectangleGeometry geometry = new RectangleGeometry(new Rect(num11, num6, Math.Max(0.01, bounds.Right - num11 - (num11 - bounds.Left)), num7));
					if (shape.FillContainsWithDetail(geometry) == IntersectionDetail.FullyContains)
					{
						num9 = num11;
					}
					else
					{
						num8 = num11;
					}
				}
				double num12 = num9 + 1.0;
				double num13 = bounds.Right - (num9 - bounds.Left) - 1.0;
				double num14 = num12;
				foreach (Rect item2 in occupied.OrderBy((Rect r) => r.Left))
				{
					Rect rect = item2;
					rect.Inflate(gap, gap);
					if (!(rect.Bottom <= num6) && !(rect.Top >= num6 + num7))
					{
						Consider(ref best, num14, Math.Min(num13, rect.Left), num6, num7);
						num14 = Math.Max(num14, rect.Right);
					}
				}
				Consider(ref best, num14, num13, num6, num7);
			}
		}
		return best;
	}

	private static void Consider(ref Rect best, double left, double right, double top, double height)
	{
		if (!(right - left < 10.0) && (best.IsEmpty || right - left > best.Width + 0.5 || (Math.Abs(right - left - best.Width) <= 0.5 && height > best.Height)))
		{
			best = new Rect(left, top, right - left, height);
		}
	}
}
