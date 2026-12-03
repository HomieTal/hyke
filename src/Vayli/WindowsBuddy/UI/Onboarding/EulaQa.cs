using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Xml;
using Microsoft.Win32;
using WindowsBuddy.BuddyCapsule.Core;
using WindowsBuddy.BuddyCapsule.Theme;
using WindowsBuddy.Services;
using WindowsBuddy.UI.Settings;

namespace WindowsBuddy.UI.Onboarding;

internal static class EulaQa
{
	public static readonly string[] ThemeOrder = new string[4] { "PureBlack", "Vivid", "EmberDark", "Silver" };

	internal static Dictionary<string, string> Snapshot(string root)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (!Directory.Exists(root))
		{
			return dictionary;
		}
		string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
		foreach (string text in files)
		{
			string text2 = text.Substring(root.Length).TrimStart('\\');
			if (IsDiagnostic(text2))
			{
				continue;
			}
			try
			{
				using FileStream inputStream = new FileStream(text, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				using SHA256 sHA = SHA256.Create();
				dictionary[text2] = BitConverter.ToString(sHA.ComputeHash(inputStream));
			}
			catch (Exception ex)
			{
				dictionary[text2] = "unreadable " + ex.GetType().Name;
			}
		}
		return dictionary;
	}

	internal static bool IsDiagnostic(string rel)
	{
		string text = rel.ToLowerInvariant();
		if (!text.StartsWith("logs\\") && !text.StartsWith("diagnostics\\") && !text.StartsWith("crash\\") && !text.StartsWith("hykejit\\") && !text.StartsWith("fonts\\"))
		{
			return text.EndsWith(".log");
		}
		return true;
	}

	internal static void ResetSandboxTrial(StringBuilder report)
	{
		if (!AppPaths.IsSandboxed || string.IsNullOrEmpty(AppPaths.InstanceSuffix))
		{
			return;
		}
		string text = TrialRegistryKey();
		if (!text.Contains("_qa"))
		{
			return;
		}
		try
		{
			Registry.CurrentUser.DeleteSubKeyTree(text, throwOnMissingSubKey: false);
			report.AppendLine("Reset sandbox trial key HKCU\\" + text);
		}
		catch (Exception ex)
		{
			report.AppendLine("Could not reset sandbox trial key: " + ex.Message);
		}
	}

	internal static string Diff(Dictionary<string, string> a, Dictionary<string, string> b)
	{
		List<string> list = new List<string>();
		foreach (string item in from x in a.Keys.Union(b.Keys, StringComparer.OrdinalIgnoreCase)
			orderby x
			select x)
		{
			bool flag = a.TryGetValue(item, out var value);
			bool flag2 = b.TryGetValue(item, out var value2);
			if (!flag)
			{
				list.Add("+" + item);
			}
			else if (!flag2)
			{
				list.Add("-" + item);
			}
			else if (value != value2)
			{
				list.Add("~" + item);
			}
		}
		if (list.Count != 0)
		{
			return string.Join(", ", list);
		}
		return "";
	}

	private static string TrialRegistryKey()
	{
		return "Software\\ModiStudio\\HykeNotch" + AppPaths.InstanceSuffix;
	}

	internal static bool TrialRegistryExists()
	{
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(TrialRegistryKey(), writable: false);
		return registryKey != null;
	}

	public static void Static(Action<bool, string> check, StringBuilder report)
	{
		string text = FindDocx();
		check(text != null, "EULA source document found (" + (text ?? "docs\\EULA_1\\HykeNotch_EULA_v1.0.docx missing") + ")");
		if (text != null)
		{
			List<KeyValuePair<string, string>> list = ReadDocx(text);
			EulaBlock[] blocks = EulaDocument.Blocks;
			int num = -1;
			for (int i = 0; i < Math.Max(list.Count, blocks.Length); i++)
			{
				if (i >= list.Count || i >= blocks.Length || list[i].Key != blocks[i].Kind.ToString() || list[i].Value != blocks[i].Text)
				{
					num = i;
					break;
				}
			}
			check(list.Count == blocks.Length && num < 0, string.Format("EULA text in the app matches the approved document word for word ({0} blocks in the app, {1} in the document{2})", blocks.Length, list.Count, (num < 0) ? "" : (", first difference at block " + num + ": '" + ((num < blocks.Length) ? blocks[num].Text : "-") + "'")));
			check(blocks.Length > 0 && blocks[0].Kind == EulaBlockKind.H1 && blocks[0].Text == "Hyke Notch End User License Agreement" && blocks.Any((EulaBlock b) => b.Text.StartsWith("Version 1.0 ")), "EULA starts with its title and the Version 1.0 line");
			check(!blocks.Any((EulaBlock b) => b.Text.Contains("drafting aid") || b.Text.Contains("Part 2") || b.Text.Contains("for the developer")), "drafting note and Part 2 (developer notes) are not shown to users");
			check(blocks.Last().Text.Contains("contact@modistudio.online") && blocks.Count((EulaBlock b) => b.Kind == EulaBlockKind.H2) == 20, "all 20 sections, ending with 20. Contact");
		}
		check(arg1: true, "agreement version is 1.0");
		check(EulaAgreement.NeedsAgreement(null, "1.0") && EulaAgreement.NeedsAgreement("", "1.0"), "no record: agreement needed");
		check(!EulaAgreement.NeedsAgreement("1.0", "1.0"), "accepted 1.0, build asks 1.0: not asked again");
		check(EulaAgreement.NeedsAgreement("1.0", "1.1") && EulaAgreement.NeedsAgreement("1.0", "2.0"), "accepted 1.0, build asks 1.1 / 2.0: asked again (version bump)");
		var array = new[]
		{
			new
			{
				Name = "1366x768 @100%",
				Area = new Rect(0.0, 0.0, 1366.0, 728.0)
			},
			new
			{
				Name = "1920x1080 @125%",
				Area = new Rect(0.0, 0.0, 1536.0, 830.0)
			},
			new
			{
				Name = "1920x1080 @150%",
				Area = new Rect(0.0, 0.0, 1280.0, 688.0)
			},
			new
			{
				Name = "1920x1080 @175%",
				Area = new Rect(0.0, 0.0, 1097.0, 590.0)
			},
			new
			{
				Name = "1920x1080 @200%",
				Area = new Rect(0.0, 0.0, 960.0, 516.0)
			},
			new
			{
				Name = "2560x1440 @200%",
				Area = new Rect(0.0, 0.0, 1280.0, 696.0)
			},
			new
			{
				Name = "3840x2160 @200%",
				Area = new Rect(0.0, 0.0, 1920.0, 1056.0)
			}
		};
		var array2 = array;
		foreach (var anon in array2)
		{
			var array3 = new[]
			{
				new
				{
					N = "tour",
					W = 760.0,
					H = 540.0
				},
				new
				{
					N = "one-time screen",
					W = 640.0,
					H = 460.0
				},
				new
				{
					N = "EULA reader",
					W = 680.0,
					H = 640.0
				}
			};
			foreach (var anon2 in array3)
			{
				double num4 = AgreementPanel.FitScale(anon2.W, anon2.H, anon.Area);
				bool flag = anon2.W * num4 <= anon.Area.Width && anon2.H * num4 <= anon.Area.Height;
				check(flag && num4 >= 0.75, $"{anon.Name}: {anon2.N} fits ({anon2.W * num4:0} x {anon2.H * num4:0} DIP, scale {num4:0.00})");
			}
		}
	}

	private static string FindDocx()
	{
		string environmentVariable = Environment.GetEnvironmentVariable("HYKE_QA_EULA_DOCX");
		if (!string.IsNullOrEmpty(environmentVariable) && File.Exists(environmentVariable))
		{
			return environmentVariable;
		}
		string text = AppDomain.CurrentDomain.BaseDirectory;
		for (int i = 0; i < 4; i++)
		{
			if (text == null)
			{
				break;
			}
			string text2 = Path.Combine(text, "docs", "EULA_1", "HykeNotch_EULA_v1.0.docx");
			if (File.Exists(text2))
			{
				return text2;
			}
			text = Path.GetDirectoryName(text.TrimEnd('\\'));
		}
		return null;
	}

	internal static List<KeyValuePair<string, string>> ReadDocx(string path)
	{
		List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
		using (ZipArchive zipArchive = ZipFile.OpenRead(path))
		{
			using Stream inStream = zipArchive.GetEntry("word/document.xml").Open();
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.Load(inStream);
			XmlNamespaceManager xmlNamespaceManager = new XmlNamespaceManager(xmlDocument.NameTable);
			xmlNamespaceManager.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main");
			foreach (XmlNode item in xmlDocument.SelectNodes("//w:body/w:p", xmlNamespaceManager))
			{
				XmlNode xmlNode2 = item.SelectSingleNode("w:pPr/w:pStyle/@w:val", xmlNamespaceManager);
				bool flag = item.SelectSingleNode("w:pPr/w:numPr", xmlNamespaceManager) != null;
				StringBuilder stringBuilder = new StringBuilder();
				foreach (XmlNode item2 in item.SelectNodes(".//w:t", xmlNamespaceManager))
				{
					stringBuilder.Append(item2.InnerText);
				}
				string text = stringBuilder.ToString();
				if (text.Trim().Length != 0)
				{
					if (text.StartsWith("Part 2."))
					{
						break;
					}
					if (!text.StartsWith("This is a drafting aid"))
					{
						string key;
						if (xmlNode2 != null && xmlNode2.Value == "Heading1")
						{
							key = "H1";
						}
						else if (xmlNode2 != null && xmlNode2.Value == "Heading2")
						{
							key = "H2";
						}
						else
						{
							key = (flag ? "LI" : "P");
						}
						list.Add(new KeyValuePair<string, string>(key, text));
					}
				}
			}
		}
		return list;
	}

	public static void Screens(Action<bool, string> check, StringBuilder report, string shots)
	{
		Directory.CreateDirectory(shots);
		NotchConfig instance = NotchConfig.Instance;
		List<string> opened = new List<string>();
		Action<string> openUrl = AgreementPanel.OpenUrl;
		Action<Window> openEula = AgreementPanel.OpenEula;
		AgreementPanel.OpenUrl = (string u) =>
		{
			opened.Add(u);
		};
		AgreementPanel.OpenEula = (Window w) =>
		{
		};
		try
		{
			string dataDir = AppPaths.DataDir;
			check(typeof(OnboardingWindow).Assembly.GetType("WindowsBuddy.UI.Onboarding.AgreementWindow") == null, "the one-time agreement screen has been removed from the build");
			Dictionary<string, string> dictionary = Snapshot(dataDir);
			report.AppendLine("  profile: " + ((dictionary.Count == 0) ? "(no files)" : string.Join(", ", dictionary.Keys.OrderBy((string k) => k))));
			EulaReaderWindow eulaReaderWindow = new EulaReaderWindow();
			eulaReaderWindow.Show();
			OnboardingQa.Pump(600);
			string rt = OnboardingQa.PageText(eulaReaderWindow);
			int num = EulaDocument.Blocks.Count((EulaBlock b) => b.Kind != EulaBlockKind.H1 && rt.Contains(b.Text));
			check(num == EulaDocument.Blocks.Length - 1, "reader shows every paragraph of the agreement (" + num + " of " + (EulaDocument.Blocks.Length - 1) + ")");
			check(eulaReaderWindow.Scroll.ScrollableHeight > 1000.0, "reader scrolls (" + eulaReaderWindow.Scroll.ScrollableHeight.ToString("0") + " DIP of text below the fold)");
			OnboardingQa.FindAll<SLink>(eulaReaderWindow).FirstOrDefault()?.RaiseClick();
			OnboardingQa.Pump(200);
			check(opened.LastOrDefault() == "https://vayli.in/eula/", "reader link opens https://vayli.in/eula/ (" + opened.LastOrDefault() + ")");
			check(Keyboard.FocusedElement == eulaReaderWindow.Scroll, "reader: focus starts on the text, so arrows and Page Down scroll it");
			OnboardingQa.Press(eulaReaderWindow, Key.Escape);
			OnboardingQa.Pump();
			check(!eulaReaderWindow.IsVisible, "reader: Esc closes it");
			string[] themeOrder = ThemeOrder;
			for (int num2 = 0; num2 < themeOrder.Length; num2++)
			{
				string text7 = (instance.AppTheme = themeOrder[num2]);
				OnboardingQa.Pump(500);
				EulaReaderWindow eulaReaderWindow2 = new EulaReaderWindow();
				eulaReaderWindow2.Show();
				OnboardingQa.Pump(600);
				Shot(check, report, eulaReaderWindow2, Path.Combine(shots, "reader_" + text7 + ".png"), "EULA reader " + text7);
				eulaReaderWindow2.Close();
				OnboardingQa.Pump(200);
			}
			instance.AppTheme = "PureBlack";
			OnboardingQa.Pump(400);
		}
		finally
		{
			AgreementPanel.OpenUrl = openUrl;
			AgreementPanel.OpenEula = openEula;
		}
	}

	private static void Shot(Action<bool, string> check, StringBuilder report, Window win, string path, string label)
	{
		OnboardingQa.Capture(win, path);
		List<string> list = ContrastScan.Scan(win, "eula/" + label);
		foreach (string item in list)
		{
			report.AppendLine("  " + item);
		}
		check(list.Count == 0, label + ": no text below 3:1 contrast (" + list.Count + " found)");
		string text = OnboardingQa.Clipped(win);
		check(text == null, label + ": nothing clipped or outside the window" + ((text != null) ? (" (" + text + ")") : ""));
	}

	private static void Peer(Action<bool, string> check, UIElement el, AutomationControlType type, string name)
	{
		AutomationPeer automationPeer = ((el != null) ? UIElementAutomationPeer.CreatePeerForElement(el) : null);
		check(automationPeer != null && automationPeer.GetAutomationControlType() == type && automationPeer.GetName() == name && (automationPeer.IsKeyboardFocusable() || !el.IsEnabled), string.Concat("screen reader: ", type, " '", name, "' (", (automationPeer != null) ? string.Concat(automationPeer.GetAutomationControlType(), " '", automationPeer.GetName(), "'") : "no peer", ")"));
	}

	private static string TabOrder(Window w, UIElement start, int count)
	{
		start.Focus();
		OnboardingQa.Pump(80);
		List<string> list = new List<string>();
		for (int i = 0; i < count; i++)
		{
			if (!(Keyboard.FocusedElement is UIElement uIElement))
			{
				break;
			}
			uIElement.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
			OnboardingQa.Pump(40);
			DependencyObject dependencyObject = Keyboard.FocusedElement as DependencyObject;
			list.Add((dependencyObject != null) ? AutomationProperties.GetName(dependencyObject) : "(none)");
		}
		return string.Join(" > ", list);
	}

	private static void KeyOn(Window w, UIElement el, Key key)
	{
		PresentationSource inputSource = PresentationSource.FromVisual(el);
		KeyEventArgs e = new KeyEventArgs(Keyboard.PrimaryDevice, inputSource, Environment.TickCount, key);
		e.RoutedEvent = Keyboard.PreviewKeyDownEvent;
		KeyEventArgs e2 = e;
		el.RaiseEvent(e2);
		if (!e2.Handled)
		{
			el.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, inputSource, Environment.TickCount, key)
			{
				RoutedEvent = Keyboard.KeyDownEvent
			});
			el.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, inputSource, Environment.TickCount, key)
			{
				RoutedEvent = Keyboard.KeyUpEvent
			});
		}
	}
}
