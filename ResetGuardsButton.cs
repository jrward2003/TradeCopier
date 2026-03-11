#region Using declarations
using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Serialization;
using System.Net.Http;

using NinjaTrader.Cbi;
using NinjaTrader.Data;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.Tools;
using NinjaTrader.NinjaScript;
#endregion

namespace NinjaTrader.NinjaScript.Indicators
{
    public class ResetGuardsButton : Indicator
    {
        private Grid hostGrid;
        private Button resetBtn;
        private TextBlock statusText;
        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };

        protected override void OnStateChange()
        {
            if (State == State.SetDefaults)
            {
                Name                    = "Reset Guards Button";
                Description             = "Adds a button to reset per-account global guards on the server.";
                IsOverlay               = true;
                Calculate               = Calculate.OnBarClose;
                IsSuspendedWhileInactive= true;

                GuardBaseUrl            = "http://127.0.0.1:8000";
                UseSelectedAccount      = false;
                AccountName             = "";
            }
            else if (State == State.Historical)
            {
                // Add UI once per chart
                if (UserControlCollection.Contains(hostGrid))
                    return;

                Dispatcher.InvokeAsync(() =>
                {
                    hostGrid = new Grid
                    {
                        Name = "ResetGuardsGrid",
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(6)
                    };

                    hostGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    hostGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    resetBtn = new Button
                    {
                        Name = "ResetGuardsBtn",
                        Content = "Reset Guards",
                        Background = new SolidColorBrush(Color.FromRgb(220, 80, 80)),
                        Foreground = Brushes.White,
                        Padding = new Thickness(8, 2, 8, 2),
                        Margin = new Thickness(4, 0, 4, 0),
                        ToolTip = "POST /pnl/reset?account=..."
                    };
                    resetBtn.Click += OnResetClick;

                    statusText = new TextBlock
                    {
                        Text = "Ready",
                        Foreground = Brushes.LightGray,
                        Margin = new Thickness(4, 0, 4, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    Grid.SetColumn(resetBtn, 0);
                    Grid.SetColumn(statusText, 1);

                    hostGrid.Children.Add(resetBtn);
                    hostGrid.Children.Add(statusText);

                    UserControlCollection.Add(hostGrid);
                });
            }
            else if (State == State.Terminated)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        if (hostGrid != null && UserControlCollection.Contains(hostGrid))
                            UserControlCollection.Remove(hostGrid);

                        if (resetBtn != null)
                            resetBtn.Click -= OnResetClick;

                        hostGrid = null;
                        resetBtn = null;
                        statusText = null;
                    }
                    catch { }
                });
            }
        }

        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            try
            {
                // Resolve account name
                string acct = ResolveAccountName();
                if (string.IsNullOrWhiteSpace(acct))
                {
                    statusText.Text = "No account set";
                    statusText.Foreground = Brushes.OrangeRed;
                    return;
                }

                string acctQ = Uri.EscapeDataString(acct);
                string url = GuardBaseUrl?.TrimEnd('/') + "/pnl/reset?account=" + acctQ;

                // Fire the POST (synchronously on click, quick timeout)
                var resp = http.PostAsync(url, new StringContent("{}", Encoding.UTF8, "application/json"))
                               .GetAwaiter().GetResult();

                if (resp.IsSuccessStatusCode)
                {
                    statusText.Text = $"Reset OK ({acct})";
                    statusText.Foreground = Brushes.LightGreen;
                }
                else
                {
                    statusText.Text = $"Reset failed ({(int)resp.StatusCode})";
                    statusText.Foreground = Brushes.OrangeRed;
                }
            }
            catch (Exception ex)
            {
                statusText.Text = "Error: " + ex.Message;
                statusText.Foreground = Brushes.OrangeRed;
            }
        }

        private string ResolveAccountName()
        {
            if (!UseSelectedAccount)
                return AccountName;

            // Try to use the chart's selected account (ChartTrader)
            try
            {
                // This is best-effort; on some builds/chart layouts SelectedAccount may be null.
                var win = Window.GetWindow(ChartControl?.Parent);
                var chart = win as Chart;
                var chartTraderProp = chart?.GetType().GetProperty("ChartTrader");
                var chartTrader = chartTraderProp?.GetValue(chart, null);
                var selAcctProp = chartTrader?.GetType().GetProperty("SelectedAccount");
                var selAcct = selAcctProp?.GetValue(chartTrader, null) as Account;

                if (selAcct != null && !string.IsNullOrEmpty(selAcct.Name))
                    return selAcct.Name;
            }
            catch { }
            // Fallback to manual property
            return AccountName;
        }

        protected override void OnBarUpdate() { /* no-op; UI only */ }

        #region Properties

        [NinjaScriptProperty]
        [Display(Name = "GuardBaseUrl", GroupName = "Guard", Order = 0)]
        public string GuardBaseUrl { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Use Selected ChartTrader Account", GroupName = "Guard", Order = 1)]
        public bool UseSelectedAccount { get; set; }

        [NinjaScriptProperty]
        [Display(Name = "Account (if not using Selected)", GroupName = "Guard", Order = 2)]
        [TypeConverter(typeof(NinjaTrader.NinjaScript.AccountNameConverter))]
        public string AccountName { get; set; }

        #endregion
    }
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private ResetGuardsButton[] cacheResetGuardsButton;
		public ResetGuardsButton ResetGuardsButton(string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			return ResetGuardsButton(Input, guardBaseUrl, useSelectedAccount, accountName);
		}

		public ResetGuardsButton ResetGuardsButton(ISeries<double> input, string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			if (cacheResetGuardsButton != null)
				for (int idx = 0; idx < cacheResetGuardsButton.Length; idx++)
					if (cacheResetGuardsButton[idx] != null && cacheResetGuardsButton[idx].GuardBaseUrl == guardBaseUrl && cacheResetGuardsButton[idx].UseSelectedAccount == useSelectedAccount && cacheResetGuardsButton[idx].AccountName == accountName && cacheResetGuardsButton[idx].EqualsInput(input))
						return cacheResetGuardsButton[idx];
			return CacheIndicator<ResetGuardsButton>(new ResetGuardsButton(){ GuardBaseUrl = guardBaseUrl, UseSelectedAccount = useSelectedAccount, AccountName = accountName }, input, ref cacheResetGuardsButton);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.ResetGuardsButton ResetGuardsButton(string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			return indicator.ResetGuardsButton(Input, guardBaseUrl, useSelectedAccount, accountName);
		}

		public Indicators.ResetGuardsButton ResetGuardsButton(ISeries<double> input , string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			return indicator.ResetGuardsButton(input, guardBaseUrl, useSelectedAccount, accountName);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.ResetGuardsButton ResetGuardsButton(string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			return indicator.ResetGuardsButton(Input, guardBaseUrl, useSelectedAccount, accountName);
		}

		public Indicators.ResetGuardsButton ResetGuardsButton(ISeries<double> input , string guardBaseUrl, bool useSelectedAccount, string accountName)
		{
			return indicator.ResetGuardsButton(input, guardBaseUrl, useSelectedAccount, accountName);
		}
	}
}

#endregion
