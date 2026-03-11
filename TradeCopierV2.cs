#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.NinjaScript;
#endregion

namespace NinjaTrader.NinjaScript.Indicators.Prop_Trader_Tools
{
	public class TradeCopierV2 : Indicator
	{
		private bool isCopyAllowed;

		private Grid uiRoot;
		private Button btnCopy;
		private ComboBox cboAccounts;
		private Button btnAddFollower;
		private ListBox lstFollowers;
		private Button btnRemoveSelected;
		private Button btnClearFollowers;
		private Border uiBorder;
		private Expander expander;

		private Account masterAccount;
		private readonly List<Account> followerAccounts = new List<Account>();

		// --- AUTO REFRESH ---
		private DispatcherTimer accountRefreshTimer;
		private List<string> lastActiveAccountNames = new List<string>();

		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description = "Replicates ChartTrader orders from a master account to follower accounts.";
				Name = "TradeCopierV2";
				IsOverlay = true;
				Calculate = Calculate.OnEachTick;

				ThisTool = "Add to a chart. Configure Master + Followers using dropdown & buttons. Toggle Copy ON.";
				MasterAccountName = string.Empty;

				// persisted follower list (no typing required if you use UI)
				FollowerAccounts = string.Empty;
			}
			else if (State == State.DataLoaded)
			{
				ResolveAccountsAndWire();
			}
			else if (State == State.Historical)
			{
				if (ChartControl != null)
				{
					Dispatcher.InvokeAsync(() =>
					{
						BuildUi();
						RefreshAccountDropdown(force: true);
						RefreshFollowerListUiFromProperty();
						StartAccountAutoRefresh();
					});
				}
			}
			else if (State == State.Terminated)
			{
				isCopyAllowed = false;

				Dispatcher.InvokeAsync(() =>
				{
					StopAccountAutoRefresh();
					DestroyUi();
				});

				UnwireAccounts();
			}
		}

		public override string DisplayName => "TradeCopierV2";

		#region UI

		private void BuildUi()
		{
			if (uiRoot != null)
				return;

			// Root grid
			uiRoot = new Grid { Margin = new Thickness(2) };

			uiRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			uiRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			uiRoot.RowDefinitions.Add(new RowDefinition { Height = new GridLength(140) }); // constrain listbox
			uiRoot.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

			uiRoot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			uiRoot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			// Copy toggle
			btnCopy = new Button
			{
				Content = "Copy OFF",
				Background = Brushes.Maroon,
				Foreground = Brushes.White,
				Margin = new Thickness(0, 0, 0, 4),
				Padding = new Thickness(8, 4, 8, 4)
			};
			btnCopy.Click += OnCopyClick;
			Grid.SetRow(btnCopy, 0);
			Grid.SetColumn(btnCopy, 0);
			Grid.SetColumnSpan(btnCopy, 2);
			uiRoot.Children.Add(btnCopy);

			// Dropdown
			cboAccounts = new ComboBox
			{
				MinWidth = 220,
				Margin = new Thickness(0, 0, 6, 4)
			};
			Grid.SetRow(cboAccounts, 1);
			Grid.SetColumn(cboAccounts, 0);
			uiRoot.Children.Add(cboAccounts);

			// Add
			btnAddFollower = new Button
			{
				Content = "Add",
				Margin = new Thickness(0, 0, 0, 4),
				Padding = new Thickness(10, 4, 10, 4),
				MinWidth = 70
			};
			btnAddFollower.Click += OnAddFollowerClick;
			Grid.SetRow(btnAddFollower, 1);
			Grid.SetColumn(btnAddFollower, 1);
			uiRoot.Children.Add(btnAddFollower);

			// Followers list
			lstFollowers = new ListBox
			{
				Margin = new Thickness(0, 0, 0, 4),
				Background = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
				Foreground = Brushes.White,
				BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
				BorderThickness = new Thickness(1),
				Height = 140
			};

			ScrollViewer.SetVerticalScrollBarVisibility(lstFollowers, ScrollBarVisibility.Auto);
			ScrollViewer.SetHorizontalScrollBarVisibility(lstFollowers, ScrollBarVisibility.Disabled);

			Grid.SetRow(lstFollowers, 2);
			Grid.SetColumn(lstFollowers, 0);
			Grid.SetColumnSpan(lstFollowers, 2);
			uiRoot.Children.Add(lstFollowers);

			// Buttons row
			var buttonRow = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Right
			};

			btnRemoveSelected = new Button
			{
				Content = "Remove Selected",
				Margin = new Thickness(0, 0, 6, 0),
				Padding = new Thickness(10, 4, 10, 4)
			};
			btnRemoveSelected.Click += OnRemoveSelectedClick;

			btnClearFollowers = new Button
			{
				Content = "Clear",
				Padding = new Thickness(10, 4, 10, 4)
			};
			btnClearFollowers.Click += OnClearFollowersClick;

			buttonRow.Children.Add(btnRemoveSelected);
			buttonRow.Children.Add(btnClearFollowers);

			Grid.SetRow(buttonRow, 3);
			Grid.SetColumn(buttonRow, 0);
			Grid.SetColumnSpan(buttonRow, 2);
			uiRoot.Children.Add(buttonRow);

			// Expander
			expander = new Expander
			{
				Header = "Trade Copier V2",
				IsExpanded = true,
				Content = uiRoot,
				Margin = new Thickness(2)
			};

			// Border
			uiBorder = new Border
			{
				Child = expander,
				Background = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)),
				BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
				BorderThickness = new Thickness(1),
				CornerRadius = new CornerRadius(6),
				Padding = new Thickness(6),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top
			};

			UserControlCollection.Add(uiBorder);
		}

		private void DestroyUi()
		{
			if (uiRoot == null)
				return;

			if (btnCopy != null) btnCopy.Click -= OnCopyClick;
			if (btnAddFollower != null) btnAddFollower.Click -= OnAddFollowerClick;
			if (btnRemoveSelected != null) btnRemoveSelected.Click -= OnRemoveSelectedClick;
			if (btnClearFollowers != null) btnClearFollowers.Click -= OnClearFollowersClick;

			if (uiBorder != null)
				UserControlCollection.Remove(uiBorder);

			btnCopy = null;
			cboAccounts = null;
			btnAddFollower = null;
			lstFollowers = null;
			btnRemoveSelected = null;
			btnClearFollowers = null;
			uiRoot = null;
			uiBorder = null;
			expander = null;
		}

		private void OnCopyClick(object sender, RoutedEventArgs e)
		{
			isCopyAllowed = !isCopyAllowed;

			if (btnCopy == null)
				return;

			if (isCopyAllowed)
			{
				btnCopy.Content = "Copy ON";
				btnCopy.Background = Brushes.DarkGreen;
			}
			else
			{
				btnCopy.Content = "Copy OFF";
				btnCopy.Background = Brushes.Maroon;
			}
		}

		// --- AUTO REFRESH TIMER START/STOP ---
		private void StartAccountAutoRefresh()
		{
			if (accountRefreshTimer != null)
				return;

			accountRefreshTimer = new DispatcherTimer(DispatcherPriority.Background);
			accountRefreshTimer.Interval = TimeSpan.FromSeconds(3);
			accountRefreshTimer.Tick += AccountRefreshTimer_Tick;
			accountRefreshTimer.Start();
		}

		private void StopAccountAutoRefresh()
		{
			if (accountRefreshTimer == null)
				return;

			accountRefreshTimer.Stop();
			accountRefreshTimer.Tick -= AccountRefreshTimer_Tick;
			accountRefreshTimer = null;
			lastActiveAccountNames = new List<string>();
		}

		private void AccountRefreshTimer_Tick(object sender, EventArgs e)
		{
			// UI thread tick. Safe to touch WPF controls.
			RefreshAccountDropdown(force: false);
		}

		private void RefreshAccountDropdown(bool force)
		{
			if (cboAccounts == null)
				return;

			try
			{
				List<string> names;

				lock (Account.All)
				{
					names = Account.All
						.Where(a => a != null)
						.Where(a =>
							// Keep SIM accounts
							a.Name.StartsWith("Sim", StringComparison.OrdinalIgnoreCase)
							// Keep accounts whose connection is currently connected
							|| (a.Connection != null && a.Connection.Status == ConnectionStatus.Connected)
						)
						.Select(a => a.Name)
						.Distinct(StringComparer.OrdinalIgnoreCase)
						.OrderBy(x => x)
						.ToList();
				}

				// only update UI if changed (prevents flicker)
				if (!force && SequenceEqualIgnoreCase(names, lastActiveAccountNames))
					return;

				lastActiveAccountNames = new List<string>(names);

				var currentSelected = cboAccounts.SelectedItem as string;

				cboAccounts.ItemsSource = names;

				// restore selection if still valid; else set to first
				if (!string.IsNullOrWhiteSpace(currentSelected) &&
				    names.Any(n => n.Equals(currentSelected, StringComparison.OrdinalIgnoreCase)))
				{
					cboAccounts.SelectedItem = names.First(n => n.Equals(currentSelected, StringComparison.OrdinalIgnoreCase));
				}
				else
				{
					cboAccounts.SelectedItem = names.Count > 0 ? names[0] : null;
				}
			}
			catch (Exception ex)
			{
				Print("TradeCopierV2 dropdown error: " + ex.Message);
			}
		}

		private static bool SequenceEqualIgnoreCase(List<string> a, List<string> b)
		{
			if (ReferenceEquals(a, b)) return true;
			if (a == null || b == null) return false;
			if (a.Count != b.Count) return false;

			for (int i = 0; i < a.Count; i++)
			{
				if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase))
					return false;
			}
			return true;
		}

		private void RefreshFollowerListUiFromProperty()
		{
			if (lstFollowers == null)
				return;

			var names = ParseAccountNames(FollowerAccounts).ToList();
			lstFollowers.ItemsSource = names;
		}

		private void PersistFollowerListFromUi()
		{
			if (lstFollowers == null)
				return;

			var names = lstFollowers.ItemsSource as IEnumerable<string>;
			var list = (names ?? Enumerable.Empty<string>())
				.Select(s => s?.Trim())
				.Where(s => !string.IsNullOrWhiteSpace(s))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToList();

			FollowerAccounts = string.Join(";", list);

			ResolveAccountsAndWire();
		}

		private void OnAddFollowerClick(object sender, RoutedEventArgs e)
		{
			if (cboAccounts == null || lstFollowers == null)
				return;

			var selected = cboAccounts.SelectedItem as string;
			if (string.IsNullOrWhiteSpace(selected))
				return;

			var current = (lstFollowers.ItemsSource as IEnumerable<string> ?? Enumerable.Empty<string>())
				.ToList();

			if (!current.Any(x => x.Equals(selected, StringComparison.OrdinalIgnoreCase)))
				current.Add(selected);

			current = current
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(x => x)
				.ToList();

			lstFollowers.ItemsSource = current;
			PersistFollowerListFromUi();
		}

		private void OnRemoveSelectedClick(object sender, RoutedEventArgs e)
		{
			if (lstFollowers == null)
				return;

			var selected = lstFollowers.SelectedItem as string;
			if (string.IsNullOrWhiteSpace(selected))
				return;

			var current = (lstFollowers.ItemsSource as IEnumerable<string> ?? Enumerable.Empty<string>())
				.Where(x => !x.Equals(selected, StringComparison.OrdinalIgnoreCase))
				.ToList();

			lstFollowers.ItemsSource = current;
			PersistFollowerListFromUi();
		}

		private void OnClearFollowersClick(object sender, RoutedEventArgs e)
		{
			if (lstFollowers == null)
				return;

			lstFollowers.ItemsSource = new List<string>();
			PersistFollowerListFromUi();
		}

		#endregion

		#region Account wiring / copier

		private void ResolveAccountsAndWire()
		{
			UnwireAccounts();

			masterAccount = null;
			followerAccounts.Clear();

			// Master
			if (!string.IsNullOrWhiteSpace(MasterAccountName))
			{
				lock (Account.All)
					masterAccount = Account.All.FirstOrDefault(a => a.Name.Equals(MasterAccountName, StringComparison.OrdinalIgnoreCase));
			}

			// Followers
			var followerNames = ParseAccountNames(FollowerAccounts).ToList();
			if (followerNames.Count > 0)
			{
				lock (Account.All)
				{
					foreach (var name in followerNames)
					{
						var acct = Account.All.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
						if (acct != null)
							followerAccounts.Add(acct);
					}
				}
			}

			if (masterAccount != null)
				masterAccount.OrderUpdate += OnMasterOrderUpdate;
		}

		private void UnwireAccounts()
		{
			try
			{
				if (masterAccount != null)
					masterAccount.OrderUpdate -= OnMasterOrderUpdate;
			}
			catch { }
		}

		private void OnMasterOrderUpdate(object sender, OrderEventArgs e)
		{
			if (!isCopyAllowed)
				return;

			if (masterAccount == null || e?.Order == null)
				return;

			if (e.Order.Account != masterAccount)
				return;

			if (e.Order.Instrument != Instrument)
				return;

			if (e.OrderState == OrderState.Submitted && e.Order.IsMarket && e.OrderState != OrderState.CancelSubmitted)
			{
				foreach (var acct in followerAccounts)
					SendOrder(acct, e.Order.OrderAction, e.Order.OrderType, e.Order.Quantity, e.Order.OrderId);
			}

			if (e.OrderState == OrderState.Filled && (e.Order.IsLimit || e.Order.IsStopMarket))
			{
				foreach (var acct in followerAccounts)
					SendOrder(acct, e.Order.OrderAction, OrderType.Market, e.Order.Quantity, e.Order.OrderId);
			}
		}

		private void SendOrder(Account acct, OrderAction action, OrderType type, int qty, string ocoOrName)
		{
			if (!isCopyAllowed || acct == null)
				return;

			try
			{
				var ord = acct.CreateOrder(
					Instrument,
					action,
					type,
					OrderEntry.Manual,
					TimeInForce.Day,
					qty,
					0,
					0,
					string.Empty,
					ocoOrName,
					DateTime.MaxValue,
					null);

				acct.Submit(new[] { ord });
			}
			catch (Exception ex)
			{
				Print($"TradeCopierV2 SendOrder error to '{acct?.Name}': {ex.Message}");
			}
		}

		private static IEnumerable<string> ParseAccountNames(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
				yield break;

			var parts = raw.Split(new[] { ';', ',', '|', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			foreach (var p in parts)
			{
				var t = p.Trim();
				if (t.Length == 0)
					continue;

				if (t.Equals("(None)", StringComparison.OrdinalIgnoreCase) || t.Equals("None", StringComparison.OrdinalIgnoreCase))
					continue;

				yield return t;
			}
		}

		protected override void OnBarUpdate()
		{
			// no bar logic
		}

		#endregion

		#region Properties

		[NinjaScriptProperty]
		[XmlIgnore]
		[Display(Name = "Support/HowToUse/SetUp -> :", Order = 0, GroupName = "0. Support")]
		public string ThisTool { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Copy from this Account", Order = 1, GroupName = "1. Replicate ChartTrader")]
		[TypeConverter(typeof(NinjaTrader.NinjaScript.AccountNameConverter))]
		public string MasterAccountName { get; set; }

		[NinjaScriptProperty]
		[Display(Name = "Follower Accounts (auto-managed)", Description = "This is auto-managed by the UI dropdown + Add/Remove buttons.", Order = 2, GroupName = "1. Replicate ChartTrader")]
		public string FollowerAccounts { get; set; }

		#endregion
	}
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private Prop_Trader_Tools.TradeCopierV2[] cacheTradeCopierV2;
		public Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(string thisTool, string masterAccountName, string followerAccounts)
		{
			return TradeCopierV2(Input, thisTool, masterAccountName, followerAccounts);
		}

		public Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(ISeries<double> input, string thisTool, string masterAccountName, string followerAccounts)
		{
			if (cacheTradeCopierV2 != null)
				for (int idx = 0; idx < cacheTradeCopierV2.Length; idx++)
					if (cacheTradeCopierV2[idx] != null && cacheTradeCopierV2[idx].ThisTool == thisTool && cacheTradeCopierV2[idx].MasterAccountName == masterAccountName && cacheTradeCopierV2[idx].FollowerAccounts == followerAccounts && cacheTradeCopierV2[idx].EqualsInput(input))
						return cacheTradeCopierV2[idx];
			return CacheIndicator<Prop_Trader_Tools.TradeCopierV2>(new Prop_Trader_Tools.TradeCopierV2(){ ThisTool = thisTool, MasterAccountName = masterAccountName, FollowerAccounts = followerAccounts }, input, ref cacheTradeCopierV2);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(string thisTool, string masterAccountName, string followerAccounts)
		{
			return indicator.TradeCopierV2(Input, thisTool, masterAccountName, followerAccounts);
		}

		public Indicators.Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(ISeries<double> input , string thisTool, string masterAccountName, string followerAccounts)
		{
			return indicator.TradeCopierV2(input, thisTool, masterAccountName, followerAccounts);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(string thisTool, string masterAccountName, string followerAccounts)
		{
			return indicator.TradeCopierV2(Input, thisTool, masterAccountName, followerAccounts);
		}

		public Indicators.Prop_Trader_Tools.TradeCopierV2 TradeCopierV2(ISeries<double> input , string thisTool, string masterAccountName, string followerAccounts)
		{
			return indicator.TradeCopierV2(input, thisTool, masterAccountName, followerAccounts);
		}
	}
}

#endregion
