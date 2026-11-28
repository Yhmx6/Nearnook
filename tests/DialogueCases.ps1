# Called inside ModelSmoke with an in-memory HTTP service and a real WPF window.
function ReplyFor($line,$owner,$span,$kind,$key,$item,$quote,$visible) {
    $candidate=$null
    if ($kind) { $candidate=@{owner=$owner;span=$span;kind=$kind;key=$key;item=$item;quote=$quote} }
    $envelope=@{whale_reply=$visible;memory=$candidate} | ConvertTo-Json -Compress
    $fixture.Output=@{choices=@(@{message=@{content=$envelope}})} | ConvertTo-Json -Depth 5 -Compress
    Say $line
    Drain
}
$originalOutput=$fixture.Output
try {
    $cases=@(
    @('我不喜欢喝荞麦茶','饮品','荞麦茶','dislike',1),
    @('我以前不喜欢喝荞麦茶，现在又喜欢了','饮品','荞麦茶','like',1),
    @('我朋友喜欢红茶，我对山楂茶情有独钟','饮品','山楂茶','like',1),
    @('我对冷萃情有独钟，而我朋友喜欢热茶','饮品','冷萃','like',1),
    @('我今天只想喝白水，我一直喜欢喝乌龙茶','饮品','乌龙茶','like',1),
    @('我一直喜欢喝金萱茶，今晚我只想喝白水','饮品','金萱茶','like',1),
    @('我朋友喜欢椰汁，我对麦茶情有独钟','饮品','椰汁','like',-1),
    @('我的弟弟对柚子茶情有独钟','饮品','柚子茶','like',-1),
    @('同桌以为我对莓果茶情有独钟','饮品','莓果茶','like',-1),
    @('我室友喜欢乌梅汁，我今天只想喝米浆','饮品','米浆','like',-1),
    @('如果我朋友喜欢可可，我对可可情有独钟','饮品','可可','like',-1),
    @('我朋友说：“我一直喜欢喝姜茶”','饮品','姜茶','like',-1),
        @('说起热饮，我对焙茶情有独钟','饮品','焙茶','like',1),
        @('每逢周末，我总是点桂花拿铁','饮品','桂花拿铁','habit',0),
        @('去咖啡店时，我往往选桂花拿铁','饮品','桂花拿铁','habit',1),
        @('说到声音，巴萨诺瓦我百听不厌','听的内容','巴萨诺瓦','like',1),
        @('这几样里面，青团最合我口味','食物','青团','like',1),
        @('说到饮品，焙茶我喝不惯了','饮品','焙茶','dislike',1),
        @('最近发现，我对陶艺情有独钟','喜好','陶艺','like',1),
        @('几种桌游里，围棋我最中意','娱乐','围棋','like',1),
        @('说到配菜，我受不了香菜','食物','香菜','dislike',1),
        @('今天我对奶盖情有独钟','饮品','奶盖','like',-1),
        @('这回松露最合我口味','食物','松露','like',-1),
        @('今晚我最中意乌梅汁','饮品','乌梅汁','like',-1),
        @('临时点一杯冰茶就好','饮品','冰茶','like',-1),
        @('我朋友最近迷上了爵士','听的内容','爵士','like',-1),
        @('我的室友说我喜欢薄荷','食物','薄荷','like',-1),
        @('她说我对猫情有独钟','喜好','猫','like',-1),
        @('假如我经常吃海带呢','食物','海带','habit',-1),
        @('比如，我通常点芋泥','食物','芋泥','habit',-1),
        @('我不一定喜欢豆花','食物','豆花','like',-1),
        @('我谈不上喜欢花椒','食物','花椒','like',-1),
        @('我不是不喜欢八角','食物','八角','dislike',-1),
        @('你觉得我对黑茶情有独钟吗？','饮品','黑茶','like',-1),
        @('昨天走过一家卖豆浆的店','饮品','豆浆','like',-1),
        @('今天脑子有点乱，你陪我坐会儿就行','喜好','安静','like',-1),
        @('这张照片我就是想给你看看','喜好','照片','like',-1),
        @('可以帮我点评这张照片的构图吗','喜好','照片','like',-1),
        @('我今天在做相册，别人喜欢逆光','喜好','逆光','like',-1),
        @('我对梨汤情有独钟','饮品','荔枝','like',-1),
        @('我对杏茶情有独钟','饮品','杏茶','dislike',-1),
        @('我对桂圆情有独钟','指令','桂圆','like',-1)
    )
    foreach($case in $cases) {
        $line,$key,$item,$kind,$expected=$case
        $span=if ($kind -eq 'habit') {'repeated'} else {'lasting'}
        ReplyFor $line 'user' $span $kind $key $item $line '我在听。'
        $u=$store.Load()[-2]
        $ok=if ($expected -lt 0) {!$u.PreferenceKey} else {$u.PreferenceValue -eq $item -and $u.Tentative -eq ($expected -eq 0) -and $u.Disliked -eq ($kind -eq 'dislike')}
        Check ($ok -and $store.Load()[-1].Text -eq '我在听。') "natural memory case $line"
    }
    $line='我对蜜桃茶情有独钟'
    ReplyFor $line 'other' 'lasting' 'like' '饮品' '蜜桃茶' $line '原来如此。'
    Check (!$store.Load()[-2].PreferenceKey) 'other owner cannot write user memory'
    ReplyFor $line 'user' 'lasting' 'like' '饮品' '蜜桃茶' '来自另一轮的文字' '原来如此。'
    Check (!$store.Load()[-2].PreferenceKey) 'quote from another turn cannot write memory'
    $line='咱俩找一天一起研究木刻吧'
    ReplyFor $line 'shared' 'event' 'shared-interest' '' '木刻' $line '好呀，我想看看木刻的纹理。'
    Check ($store.Load()[-2].Branch -eq '木刻') 'shared branch has evidence from both speakers'
    $line='咱俩找一天一起研究版画吧'
    ReplyFor $line 'shared' 'event' 'shared-interest' '' '版画' $line '我想下次再说。'
    Check (!$store.Load()[-2].Branch) 'shared candidate without assistant engagement is dropped'
    $line='我刚才言重了，咱俩把话讲开吧'
    ReplyFor $line 'user' 'event' 'repair' '' '' $line '好，我们慢慢聊。'
    Check ($store.Load()[-2].Scene -eq 'repair') 'grounded repair event uses relationship history'
    $line='这张照片我就是想给你看看'
    ReplyFor $line 'user' 'event' 'listen' '' '' $line '好，我陪你看。'
    Check ($store.Load()[-2].Scene -eq 'listen' -and !$store.Load()[-2].PreferenceKey) 'sharing can affect this moment without a lasting instruction'
    $line='说起早餐，我对米糕情有独钟'
    $lock=[IO.File]::Open($file,'Open','Read','Read')
    try { ReplyFor $line 'user' 'lasting' 'like' '食物' '米糕' $line '记下了这次聊天。'
        Check (!([WhaleChat.PreferenceMemory]::Entries($store.Load()) | Where-Object PreferenceValue -eq '米糕')) 'failed save commits no model candidate'
    } finally { $lock.Dispose() }
    $calls=$fixture.Count; Click 'Send'; Drain
    Check ($fixture.Count -eq $calls -and $store.Load()[-2].Mentions -eq 1 -and $store.Load()[-2].PreferenceValue -eq '米糕') 'retry commits model evidence once without another paid call'
    $fixture.Output=$originalOutput
    Say '我心烦的时候，一般都想先安静一会儿'
    Check ($store.Load()[-2].PreferenceKey -eq '心烦时的陪伴') 'lasting style retains its condition'
    $w.Close(); $w=Window
    foreach($i in 1..6) { Say "错开话题 $i" }
    Say '我有点心烦'
    $body=$fixture.Body | ConvertFrom-Json
    Check ($body.messages[-2].content.Contains('先安静陪伴') -and $body.messages[-1].content -eq '我有点心烦') 'scoped style recalled beyond window after restart'
    Say '帮我点评构图'; $body=$fixture.Body | ConvertFrom-Json
    Check (!$body.messages[-2].content.Contains('先安静陪伴')) 'unrelated photo review excludes distressed-user preference snapshot'
    Say '我心烦的时候，通常想听你的建议'
    $styles=@([WhaleChat.PreferenceMemory]::Entries($store.Load()) | Where-Object PreferenceKey -eq '心烦时的陪伴')
    Check ($styles.Count -eq 1 -and $styles[0].PreferenceValue -eq '一起想办法') 'changing style replaces earlier evidence'
    Say '我心烦的时候，一般希望你先听，以后先听我说。'
    Check (([WhaleChat.PreferenceMemory]::Entries($store.Load())|Where-Object PreferenceKey -eq '心烦时的陪伴').PreferenceValue -eq '先安静陪伴') 'scope survives a sentence that also contains a global-sounding phrase'
    DeskForget '心烦时的陪伴'; $w.Close(); $w=Window
    $state=[WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow)
    Check (!$state.Impression.Contains('希望我先听') -and !$state.Thought.Contains('给的建议')) 'forgotten scoped style does not persist as a lasting impression or current thought'
    Say '我又心烦了'
    Check (!$fixture.Body.Contains('一起想办法') -and !$fixture.Body.Contains('先安静陪伴')) 'forget removes scoped style and old context'
} finally { $fixture.Output=$originalOutput }

