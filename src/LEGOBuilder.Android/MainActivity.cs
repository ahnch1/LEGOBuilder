using Android.Views;
using Android.Widget;
using LEGOBuilder.Core;

namespace LEGOBuilder.Droid;

/// <summary>첫 화면 (환경 구성용 뼈대): 프로그램 제목 · 버전</summary>
[Activity(Label = "@string/app_name", MainLauncher = true, Theme = "@android:style/Theme.Material.Light.NoActionBar")]
public class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var page = new LinearLayout(this) { Orientation = Orientation.Vertical };
        page.SetGravity(GravityFlags.Center);
        page.SetBackgroundColor(Android.Graphics.Color.Rgb(250, 250, 250));
        page.SetFitsSystemWindows(true); // 상태 표시줄 · 내비게이션 바 밑으로 들어가지 않게

        var title = new TextView(this) { Text = AppInfo.Title, TextSize = 24 };
        title.SetTextColor(Android.Graphics.Color.Rgb(33, 33, 33));
        page.AddView(title);

        SetContentView(page);
    }
}
