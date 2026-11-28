#if DESKTOP_GLASS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
namespace WhaleChat {
public sealed partial class ChatWindow {
    bool glassPageVisible=true;
    sealed class UiCommand {
        public string requestId {get;set;} public string action {get;set;} public string targetId {get;set;}
        public string expectedRevision {get;set;} public Dictionary<string,string> payload {get;set;}
        public string Get(string key){string v;return payload!=null && payload.TryGetValue(key,out v)?(v??""):"";}
    }
    readonly Dictionary<string,object> receipts=new Dictionary<string,object>();
    readonly Dictionary<string,string> commandHashes=new Dictionary<string,string>();
    static string Signature(string content){
        using(var sha=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content)));
    }
    readonly HashSet<string> inFlight=new HashSet<string>();
    void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    Message UiRow(string id){return history.FirstOrDefault(m=>m.MessageId==id);}
    static string ConfigRevision(ModelSettings model){
        return Signature(model.BaseUrl+"|"+model.Model+"|"+model.Protocol+"|"+model.VisionEnabled+"|"+model.Enabled+"|"+model.ThinkingEnabled+"|"+model.HasKey);
    }
    static string UiDate(Message m){return m.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm");}
    bool UiFactAvailable(Message row){return IdentityLedger.Usable(row,history) || row.ContextBlocked && row.Scene=="forgotten" && (row.SourceIds??new string[0]).Any(id=>history.Any(m=>m.MessageId==id && m.MessageId!=row.MessageId && m.RequestSignature!=null)) && (row.ContextSources??new string[0]).All(r=>IdentityLedger.ReferenceUsable(r,history));}
    object UiSettings(){return new {revision=ConfigRevision(settings),settings.Enabled,settings.Model,settings.BaseUrl,settings.HasKey,settings.Protocol,settings.VisionEnabled,settings.ThinkingEnabled,qwen=semantic.Status};}
    object UiRole(){var r=session.ReadRoleplay();return new {token=Roleplay.Token(r),status=r==null?"ended":r.Status,name=r==null?"":r.Definition.Name};}
    object UiEditor(){return new {draft=draft.Text,busy=request!=null,photos=(draftPhotos??new string[0]).Select(PhotoUrl).ToArray(),
        cancelled=Get<TextBlock>("Issue").Text=="已取消，文字留在输入框。",
        notice=Get<DockPanel>("Notice").Visibility==Visibility.Visible?Get<TextBlock>("Issue").Text:"",savePending=awaitingSave!=null||pendingRoleAnswer!=null,
        mode=settings.Enabled?"在线 · "+settings.Model:"本地模拟对话",quiet=FollowUps.Quiet(history),activity=session.LastDecision.Outcome,role=UiRole()};}
    readonly Dictionary<string,int> delivered=new Dictionary<string,int>();
    object UiHistory(bool delta=false){
        var chat=history.Where(m=>!m.ConsoleEvent).ToList();int first=Math.Max(0,chat.Count-glassLimit);
        if(delta && delivered.Count>0){int anchor=chat.FindIndex(m=>delivered.ContainsKey(m.MessageId));if(anchor>=0)first=Math.Min(first,anchor);}
        var question=PhotoReference.Pending(history,DateTime.UtcNow);
        var page=chat.Skip(first).ToList();var changed=page.Where(m=>!delta || !delivered.ContainsKey(m.MessageId) || delivered[m.MessageId]!=m.Revision).ToList();
        delivered.Clear();foreach(var m in page)delivered[m.MessageId]=m.Revision;
        return new {older=first>0,order=page.Select(m=>m.MessageId),delta=delta,messages=changed.Select(m=>new {id=m.MessageId,m.Revision,scope=m.Scope??"unknown",m.Proactive,m.Mine,m.Text,date=UiDate(m),m.ReadingLink,m.JournalLink,
            photos=(m.PhotoPreviews??new string[0]).Select(PhotoUrl).ToArray()}).ToArray(),
            question=question==null?null:question.MessageId,options=question==null?null:PhotoReference.Options(history,question.PhotoChange).Select(i=>new {i.Key,i.Label,src=PhotoUrl(i.Preview)}).ToArray()};
    }
    void NotifyCompanionUi(bool historyChanged){
        if(!glassReady||closed)return;
        glassHistoryDirty|=historyChanged;if(glassQueued)return;glassQueued=true;
        View.Dispatcher.BeginInvoke(new Action(delegate{
            glassQueued=false;if(!glassReady||closed)return;
            try{PostGlass(new {kind="editor",editor=UiEditor()});
                if(glassHistoryDirty){glassHistoryDirty=false;PostGlass(new {kind="history",history=UiHistory(true)});}
            }catch(Exception e){PostGlass(new {kind="notice",text=e.Message});}
        }),DispatcherPriority.Background);
    }
    string ChatSource(string id){
        var row=UiRow(id);if(row==null || row.ContextBlocked)return null;
        if(!row.ConsoleEvent)return id;
        if(row.Journal!=null)return row.Journal.SourceId;
        return history.Where(m=>!m.ConsoleEvent && !m.ContextBlocked && m.ReadingLink==id).Select(m=>m.MessageId).FirstOrDefault();
    }
    object UiPage(string page){
        var now=DateTime.UtcNow;var rows=ScopePolicy.Companion(history);var appointment=FollowUps.Current(rows);
        var due=appointment==null?null:new {id=appointment.MessageId,topic=appointment.FollowUpTopic,time=appointment.FollowUpDue.HasValue?appointment.FollowUpDue.Value.ToLocalTime().ToString("g"):""};
        if(page=="settings")return new {model=UiSettings(),due,quiet=FollowUps.Quiet(rows)};
        if(page=="books"){var b=session.ManageBooks();return new {diary=b.Diary.OrderByDescending(d=>d.When).Select(d=>new {d.Day,d.Heading,d.Body,d.SourceId,revision=UiRow(d.SourceId).Revision,chatId=ChatSource(d.SourceId)}),
            album=b.Album.Select(a=>new {id=a.Row.Journal.Id,a.Row.Journal.Title,a.Row.Journal.Caption,date=UiDate(a.Row),source=a.Source.MessageId,src=PhotoUrl(a.Source.PhotoPreviews[a.Row.Journal.PhotoIndex]),key=PhotoReference.Key(a.Source,a.Row.Journal.PhotoIndex),held=PhotoReference.Held(rows,a.Source,a.Row.Journal.PhotoIndex,now)}),
            reading=SlowReading.Pages(rows).AsEnumerable().Reverse().Select(m=>new {id=m.MessageId,date=UiDate(m),title=SlowReading.Position(m,rows),m.Reading.Quote,m.Reading.Feeling,chatId=ChatSource(m.MessageId)}),
            muted=SlowReading.Muted(rows,now),daily=SlowReading.Daily(rows,now),discovery=ReadingDiscovery.Status(rows)};}
        if(page=="her"){var state=session.ReadState(now);var p=session.ReadProfile();var active=GrowthEngine.Active(rows,p);
            return new {p.Identity,p.Nature,p.Self,p.Voice,p.Interests,p.Deep.Name,p.Deep.Values,p.Deep.Learning.Enabled,p.Deep.Learning.LockedDimensions,dimensions=LearningPolicy.Dimensions,p.ProfileRevisionId,
            preset=WhalePersona.Diner(),profileSources=state.RelationshipSources.Concat(new[]{state.ImpressionSource}).Where(m=>m!=null&&!m.ContextBlocked).Select(m=>new {id=m.MessageId,m.Text}),state.Mood,state.Thought,state.Impression,state.Relationship,reflections=ReflectionEngine.Current(rows,now).Select(n=>new {statement=n.Statement,reason=n.Reason,sources=n.Supports.Concat(n.Counters).Distinct().Select(UiRow).Where(m=>m!=null&&!m.ContextBlocked).Select(m=>new {id=ChatSource(m.MessageId),m.Text})}),role=UiRole(),due,quiet=FollowUps.Quiet(rows),settings.ThinkingEnabled,
            wishes=CompanionWishes.Records(rows).Select(m=>new {m.WishTopic,m.WishQuote,m.WishState}),trace=session.Trace().Select(t=>new {t.Reason,t.Outcome}),
            pending=GrowthEngine.Pending(rows,p,now),growth=GrowthEngine.History(rows).Reverse().Select(g=>new {g.Id,g.Series,field=GrowthEngine.Label(g.Field),g.Day,g.Reason,g.Before,g.After,g.Stage,g.Contexts,g.CounterContext,
            active=active.Any(x=>x.Id==g.Id),supports=(g.Supports??new string[0]).Select(UiRow).Where(m=>m!=null&&!m.ContextBlocked&&!rows.Any(x=>x.GrowthCommand=="exclude"&&x.GrowthTarget==m.MessageId)).Select(m=>new {id=m.MessageId,m.Text}),
            effect=rows.Where(m=>m.GrowthUse==g.Series&&!m.ContextBlocked).Select(m=>new {id=m.MessageId,m.Text}).LastOrDefault()}),
            practice=rows.Where(m=>m.Practice!=null&&!m.ContextBlocked).Select(m=>new {id=m.MessageId,m.Revision,m.Practice.Note,m.Practice.Feedback})};}
        if(page=="memory"){
            LoadSky();var stars=skyRecords.Where(s=>UiFactAvailable(s.Row)).ToArray();
            var last=history.LastOrDefault(m=>!m.ConsoleEvent&&!m.Mine&&!m.ContextBlocked);
            return new {records=stars.Select(s=>new {id=s.Kind==3?s.Row.PreferenceId:s.Row.MemoryId,source=s.Row.MessageId,locatable=!s.Row.ConsoleEvent&&!s.Row.ContextBlocked,s.Row.Revision,kind=MemoryStar.Kinds[s.Kind],name=s.Title,value=s.Kind==3?s.Row.PreferenceValue:s.Row.MemoryNote,s.Row.Disliked,date=UiDate(s.Row),quote=s.Row.ContextBlocked?"原始依据已撤回":s.Row.ConsoleEvent?"手动或派生记录":s.Row.Text,
                impact=history.Count(m=>(m.ContextSources??new string[0]).Any(x=>x.StartsWith(s.Row.MessageId+"@"))),x=s.Place.X,y=s.Place.Y}),
                edges=stars.SelectMany((a,i)=>stars.Skip(i+1).Where(b=>a.Link(b)>0).Select(b=>new[]{a.Row.MessageId,b.Row.MessageId})),
                expired=rows.Where(m=>m.MemoryTier=="removed"||m.ContextBlocked && !UiFactAvailable(m) && m.MemoryId!=null).Select(m=>new {date=UiDate(m),id=m.MessageId}),
                basis=(last==null?new string[0]:last.ContextSources??new string[0]).Where(r=>IdentityLedger.ReferenceUsable(r,history)).Select(r=>history.FirstOrDefault(m=>m.MessageId==r.Split('@')[0]||m.MemoryId==r.Split('@')[0]||m.PreferenceId==r.Split('@')[0])).Where(m=>m!=null).Select(m=>new {id=m.MessageId,text=m.PreferenceValue!=null?m.DisplayValue:m.MemoryNote??m.Text})};}
        throw new ArgumentException("页面不存在。");
    }
    async void OnCompanionUiMessage(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(closed||e.Source!=GlassPage||glass==null)return;
        UiCommand c=null;bool ownsRequest=false;
        try{c=glassJson.Deserialize<UiCommand>(e.WebMessageAsJson);
            if(c==null||string.IsNullOrWhiteSpace(c.requestId)||c.requestId.Length>128)return;
            string signature=Signature(e.WebMessageAsJson),prior;
            if(commandHashes.TryGetValue(c.requestId,out prior)&&prior!=signature){
                PostGlass(new {kind="result",c.requestId,ok=false,message="请求标识已用于其他操作。",statePatch=(object)null});return;
            }
            object cached;if(receipts.TryGetValue(c.requestId,out cached)){PostGlass(cached);return;}
            if(!inFlight.Add(c.requestId))return;
            ownsRequest=true;
            commandHashes[c.requestId]=signature;
            object result;
            if(c.action=="attachFiles"){
                Require(glassReady&&Get<ContentControl>("GlassHost").IsVisible&&readable&&request==null&&awaitingSave==null,"请先完成当前请求。");
                var files=e.AdditionalObjects.OfType<CoreWebView2File>().Select(f=>f.Path).ToArray();LoadPhotos(files);result=null;
            }else result=await UiRun(c);
            var response=new {kind="result",c.requestId,ok=true,message="",statePatch=result};
            if(!new[]{"page","search","ready","handoff","older","locate"}.Contains(c.action)){
                if(receipts.Count>=512){string oldest=receipts.Keys.First();receipts.Remove(oldest);commandHashes.Remove(oldest);}receipts[c.requestId]=response;}
            else commandHashes.Remove(c.requestId);
            PostGlass(response);
        }catch(Exception ex){PostGlass(new {kind="result",requestId=c==null?"":c.requestId,ok=false,message=ex.GetBaseException().Message,statePatch=(object)null});}
        finally{if(ownsRequest){inFlight.Remove(c.requestId);if(!receipts.ContainsKey(c.requestId))commandHashes.Remove(c.requestId);}}
    }
    async Task<object> UiRun(UiCommand c){
        string a=c.action,id=c.targetId,rev=c.expectedRevision;Func<string,string> v=c.Get;
        if(a=="ready"){EndGlassStartup();delivered.Clear();glassReady=true;ShowGlass(!DeskOpen&&readable&&!settingsUnreadable);NotifyGlass(true);return null;}
        Require(glassReady&&Get<ContentControl>("GlassHost").IsVisible,"请返回聊天窗口。");
        session.Touch(DateTime.UtcNow);
        if(a=="window"){if(id=="close")View.Close();else if(id=="minimize")SystemCommands.MinimizeWindow(View);else ToggleMaximize();return null;}
        if(a=="page"){if(session.RefreshConversation())NotifyGlass(true);if(id=="her" && CompanionProfiles.Read(store.CardPath).ProfileRevisionId!=card.ProfileRevisionId)session.ReloadProfile();return UiPage(id);}
        if(a=="surface"){glassPageVisible=id=="chat";return null;}
        if(a=="composition"){composing=v("active")=="true";return null;}
        if(a=="handoff"){if(request==null&&!session.IsResponding)draft.Text=v("text");return null;}
        if(a=="cancel"){session.Interrupt("用户取消当前请求",DateTime.UtcNow);return null;}
        if(a=="send"||a=="pick"){
            Require(request==null&&!session.IsResponding&&!DeskOpen,"已有回复正在进行。");
            string text=v("text").Trim();
            string destination=IsMemoryCommand(text)?"memory":new[]{"安静模式","恢复回访","暂停回访","取消回访"}.Contains(text)?"settings":null;
            if(text.StartsWith("忘记枝条：")||text.StartsWith("忘记枝条:")||System.Text.RegularExpressions.Regex.IsMatch(text,@"^(?:暂停|恢复|结束|取消)(?:摄影|音乐)?心愿$"))destination="her";
            if(destination!=null && a=="send" && ScopePolicy.IsCompanion(ScopePolicy.Classify(text,session.ReadRoleplay(),v("outside")=="true"))){
                PostGlass(new {kind="navigate",page=destination});draft.Clear();return UiEditor();
            }
            if(session.RefreshConversation())NotifyGlass(true);Require(v("roleToken")==Roleplay.Token(session.ReadRoleplay()),"角色状态已改变，请核对后重新发送。");var tail=history.LastOrDefault();draft.Text=v("text");Get<CheckBox>("OutsideRole").IsChecked=v("outside")=="true";
            Require(a=="pick"||send.IsEnabled,"请填写消息或检查图片设置。");
            await SubmitTurn(a=="pick"?id:null,a=="pick"?rev:null);
            Require(history.LastOrDefault()!=tail && awaitingSave==null && pendingRoleAnswer==null,Get<TextBlock>("Issue").Text);return UiEditor();
        }
        if(a=="older"){glassLimit+=PageSize;return UiHistory();}
        if(a=="locate"){var chat=history.Where(m=>!m.ConsoleEvent).ToList();int i=chat.FindIndex(m=>m.MessageId==id&&!m.ContextBlocked&&m.MemoryTier!="removed");Require(i>=0,"原话已失效或无法定位。");glassLimit=Math.Max(glassLimit,chat.Count-i);return UiHistory();}
        if(a=="search"){var b=session.OpenBooks();string q=v("q"),kind=v("kind");var results=new List<object>();
            Action<string,string,string> add=(type,key,text)=>{if((kind=="全部"||kind==type)&&!string.IsNullOrEmpty(text)&&text.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0)results.Add(new {type,id=key,text=text});};
            foreach(var m in history.Where(m=>!m.ConsoleEvent&&!m.ContextBlocked&&m.MemoryTier!="removed").Reverse()){add("聊天",m.MessageId,m.Text);if(m.PhotoPreviews!=null)add("照片",m.MessageId,m.Text+" "+string.Join(" ",m.PhotoDescriptions??new string[0]));}
            foreach(var d in b.Diary)add("日记",ChatSource(d.SourceId),d.Body);foreach(var p in b.Album)add("照片",p.Source.MessageId,p.Row.Journal.Caption);
            foreach(var m in SlowReading.Pages(history)){var link=history.FirstOrDefault(x=>x.ReadingLink==m.MessageId&&!x.ConsoleEvent&&!x.ContextBlocked);add("阅读",link==null?null:link.MessageId,SlowReading.Position(m,history)+" "+m.Reading.Quote+" "+m.Reading.Feeling);}return results.Take(250).ToArray();}
        if(a=="diagnostics"){ShowGlass(false);ShowMemory(true);return null;}
        if(a=="export"){ExportRecent();return null;}
        if(a=="install"){Get<Button>("InstallQwen").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return null;}
        if(a=="material"){int tint=int.Parse(v("tint")),level=int.Parse(v("frost"));Require(tint>=0&&tint<=100&&level>=0&&level<=3,"无效材质。");NativeTheme.SetOptics(View,v("bend")+",0.5");NativeTheme.SetMaterial(View,tint,level);return null;}
        Require(readable&&request==null&&awaitingSave==null,"请先完成当前回复或重试保存。");
        session.RefreshConversation();
        switch(a){
        case "photo":ChoosePhotos();break;
        case "removePhoto":int n=int.Parse(id);Require(draftPhotos!=null&&n>=0&&n<draftPhotos.Length,"图片已变化。");var kept=draftPhotos.Where((p,i)=>i!=n).ToArray();var vision=draftVision==null?null:draftVision.Where((p,i)=>i!=n).ToArray();SetPhotos(kept.Length==0?null:kept);draftVision=vision;break;
        case "role":session.ChangeRoleplay(id,id=="start"?new RoleplayDefinition{Name=v("name"),Identity=v("identity"),Tone=v("tone"),Rules=v("rules")}:null,rev,c.requestId);RoleChanged();break;
        case "profile":case "preset":
            var profile=session.ReadProfile();Require(profile.ProfileRevisionId==rev,"人格设定版本已变化，请重新核对。");
            if(a=="preset")profile=WhalePersona.Apply(profile);else{profile.Identity=v("Identity");profile.Nature=v("Nature");profile.Voice=v("Voice");profile.Self=v("Self");profile.Interests=v("Interests");profile.Deep.Name=v("Name");profile.Deep.Values=v("Values");profile.Deep.Learning.Enabled=v("Enabled")=="true";profile.Deep.Learning.LockedDimensions=LearningPolicy.Dimensions.Where(k=>v(k)=="true").ToArray();}
            session.SaveCard(profile);break;
        case "growth":session.CorrectGrowth(v("op"),id,rev);break;
        case "practice":Require(UiRow(id)!=null&&UiRow(id).Revision.ToString()==rev,"练习版本已变化。");session.ReviewPractice(id,v("feedback"));break;
        case "diaryRemove":Require(UiRow(id)!=null && UiRow(id).Revision.ToString()==rev,"日记依据已更新，请重新打开手记。");session.OmitDiaryPassage(id);break;
        case "memoryEdit":case "forget":
            Require(!string.IsNullOrEmpty(id),"请选择有效记录。");Require(history.Any(m=>(m.MemoryId==id||m.PreferenceId==id)&&UiFactAvailable(m)&&m.MemoryTier!="removed"),"记忆来源已失效。");
            store.ReviseMemory(c.requestId,id,int.Parse(rev),v("value"),a=="forget",v("dislike")=="true");session.RefreshConversation();break;
        case "model":case "testModel":
            if(a=="model")Require(rev==ConfigRevision(ModelSettings.Load(store.ModelSettingsPath)),"模型设置已变化，请核对后再保存。");
            var model=settings.Change(v("url"),v("model"),v("key"),a=="testModel"||v("enabled")=="true");
            model.Protocol=ModelProtocol.Normalize(v("protocol"));model.VisionEnabled=v("vision")=="auto"?(bool?)null:v("vision")=="true";
            if(a=="testModel"){await api.CompleteAsync(model.NewTurn(),"请回复 OK。",new List<Message>(),CancellationToken.None);return "已收到模型回复。";}
            model.Save(store.ModelSettingsPath);settings=model;settingsUnreadable=false;break;
        case "thinking":
            var updated=settings.NewTurn();updated.ThinkingEnabled=v("value")=="true";updated.Save(store.ModelSettingsPath);settings=updated;UpdateThinkingControl();break;
        default:UiLedgerCommand(c);break;
        }
        UpdateEditor();UpdateFollowUp();Render();NotifyGlass(true);return new {editor=UiEditor(),role=UiRole(),profileRevision=card.ProfileRevisionId};
    }
    void UiLedgerCommand(UiCommand c){
        var next=session.BeginChange();var m=new Message(true,""){ConsoleEvent=true,RequestId=c.requestId,RequestSignature=Signature(glassJson.Serialize(c))};string value=c.Get("value");
        var receipt=next.FirstOrDefault(x=>x.RequestId==c.requestId);if(receipt!=null){Require(receipt.RequestSignature==m.RequestSignature,"操作标识已用于其他内容。");return;}
        switch(c.action){
        case "quiet":m.QuietMode=value=="true";break;
        case "schedule":case "cancelDue":
            var previous=FollowUps.Current(next);Require((previous==null?"none":previous.MessageId)==c.expectedRevision,"约定已更新，请核对当前话题。");
            if(c.action=="schedule"){int minutes;Require(int.TryParse(c.Get("minutes"),out minutes)&&minutes>=1&&minutes<=10080&&!string.IsNullOrWhiteSpace(value),"请填写话题和 1 至 10080 分钟。");
                Require(FollowUps.Bind(m,next,value),"请写明对应的名字或地点。");m.FollowUpTopic=value;m.FollowUpDue=m.When.AddMinutes(minutes);m.FollowUpState="pending";}
            else Require(previous!=null,"当前没有约定。");
            if(previous!=null)next[next.IndexOf(previous)]=previous.WithFollowUpState(c.action=="schedule"?"replaced":"cancelled");break;
        case "reading":Require(new[]{"daily","occasionally","pause","open"}.Contains(value),"无效阅读设置。");if(value=="daily"||value=="occasionally")m.ReadingFrequency=value;else m.ReadingMute=value;break;
        case "photoPolicy":
            var source=UiRow(c.Get("source"));Require(source!=null&&ScopePolicy.IsCompanion(source)&&!source.ContextBlocked&&source.PhotoAllowed!=false&&source.PhotoPreviews!=null&&Enumerable.Range(0,source.PhotoPreviews.Length).Any(i=>PhotoReference.Key(source,i)==c.targetId),"照片来源已失效。");
            m.PhotoChange=new PhotoChange{Action=value=="true"?"pause":"resume",Keys=new[]{c.targetId}};break;
        case "addMemory":
            string name=c.Get("name");Require(!string.IsNullOrWhiteSpace(name)&&!name.Contains("=")&&!string.IsNullOrWhiteSpace(value),"请填写名称与内容。");
            if(c.Get("kind")=="偏好"){Require(!PreferenceMemory.Entries(next).Any(x=>x.PreferenceKey==name&&x.PreferenceValue==value),"偏好已存在。");m.PreferenceKey=name;m.PreferenceValue=value;m.Mentions=1;}
            else{Require(!session.ReadArchive().Any(x=>x.MemoryName==name),"名称已存在。");var entry=new Message(true,"永久记住："+name+"="+value);string result=MemoryCycle.Respond(entry,next);Require(entry.MemoryTier=="permanent",result);m.MemoryTier=entry.MemoryTier;m.MemoryName=entry.MemoryName;m.MemoryNote=entry.MemoryNote;m.MemoryDate=entry.MemoryDate;}break;
        default:throw new ArgumentException("不支持的操作。");
        }
        next.Add(m);session.Commit(next);
    }
}
}
#endif