@echo off
setlocal
set "target=WhaleChat.exe"
if not "%~1"=="" set "target=%~1"
cd /d "%~dp0"
set "kind=winexe"
set "fixture="
set "defines=/define:DESKTOP_GLASS"
if /i "%~1"=="--fixture-keys" (
    if not exist build mkdir build
    set "target=build\WhaleChat.Fixture.dll"
    set "kind=library"
    set "defines=/define:WHALECHAT_FIXTURE_KEYS"
    set "fixture=tests\FixtureKeys.cs"
)
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%fx%\csc.exe" /nologo /optimize+ /target:%kind% %defines% /platform:anycpu /codepage:65001 /out:"%target%" /resource:NativeGlass.xaml,WhaleChat.NativeGlass.xaml /resource:Window.xaml,WhaleChat.Window.xaml /resource:Near.xaml,WhaleChat.Near.xaml /resource:Books.xaml,WhaleChat.Books.xaml /r:System.Drawing.dll /r:System.Net.Http.dll /r:System.Security.dll /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.Runtime.Serialization.dll /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" App.cs NativeTheme.cs Chat.cs WhalePersona.cs CompanionProfile.cs LearningPolicy.cs MixedIntent.cs PhotoReference.cs PhotoComparison.cs LearningProposal.cs GrowthEngine.cs DevelopmentDirection.cs GrowthView.cs GrowthTimeline.cs ScopePolicy.cs RoleplaySession.cs RoleplayChat.cs RoleplayView.cs IdentityLedger.cs ContentProvenance.cs OwnTaste.cs Agency.cs DecisionLoop.cs CompanionSession.cs ReadingShelf.cs ClassicShelf.cs WorldShelf.cs ReadingDiscovery.cs WikiBooks.cs ReadingTaste.cs SlowReading.cs PhotoJournal.cs ReflectionEngine.cs JournalView.cs PersonalBooks.cs DiaryRecall.cs EverydayHistory.cs EverydayContinuity.cs EverydayClues.cs EverydayCare.cs EverydayReply.cs EverydaySimilarity.cs BooksView.cs ConversationMemory.cs PreferenceRecall.cs PreferenceLearning.cs DialogueLearning.cs LocalQwen.cs SemanticRecall.cs MemoryCycle.cs FollowUps.cs CompanionWishes.cs Character.cs PhotoTaste.cs PhotoAttachments.cs NearWindow.cs ModelApi.cs ModelProtocol.cs TurnPipeline.cs EverydayArchive.cs ChatWindow.cs DesktopIndex.cs ControlDesk.cs MemorySky.cs DesktopGlass.cs CompanionUiBridge.cs /r:vendor\WebView2\lib\net462\Microsoft.Web.WebView2.Core.dll /r:vendor\WebView2\lib\net462\Microsoft.Web.WebView2.Wpf.dll %fixture%
exit /b %errorlevel%
