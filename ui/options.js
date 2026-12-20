'use strict';
const themes='google google_plus aqua azure luna ink lost_temple dark_temple starcraft solarized_rock tintin brasil doraemon espagna gholabok kuma_shuzboz kuon macau nba skype xbox_silver youtube so_young smurfs wii android cool_breeze modern_warfare brisk starcraft_ii steam flypy metroblue psionics'.split(' ');
const shift={noop:'不切换',inline_ascii:'临时英文',commit_text:'上屏首选',commit_code:'上屏编码',clear:'清空后切换'};
const fuzzy=['zh_z_bufen','n_l_bufen','r_l_bufen','r_y_bufen','hu_f_buhun','eng_ong_bufen','en_eng_bufen'];
const base=[
 ['基本输入',[
 ['pageSize','每页候选数',10,[1,10]],['simple','默认简体中文',true,null,'输入时也可按 Ctrl + Shift + 4 切换。'],
 ['ascii','启动时使用英文',false],['full','默认全角',false],['punct','使用英文标点',false],['digit','保留数字分隔符',false,null,'开启后，数字中的逗号和句点使用半角。']]],
 ['候选窗口',[
 ['horizontal','横向排列',false],['theme','配色方案','google',themes],['font','候选字体','Microsoft YaHei'],['fontSize','候选字号',18,[6,72]],
 ['labelSize','序号字号',16,[0,72]],['commentSize','注释字号',14,[0,72]],['inline','嵌入式拼音',false,null,'在应用的编辑位置显示拼音。']]],
 ['快捷键',[
 ['hotkey','方案菜单','F4',['F4','Control+grave','Control+Shift+grave','Control+F4','F8','F10']],
 ['left','左 Shift','noop',shift],['right','右 Shift','noop',shift],['brackets','用方括号翻页',false]]],
 ['本地统计',[
 ['count','记录输入统计',true,null,'统计上屏字符数和编码增长次数。关闭后保留旧数据。'],
 ['timestamp','记录编码增长时间',true,null,'仅记录时间，不保存按键和上屏原文。']]]
];
const expert=[
 ['拼音与学习',[
 ['learn','启用用户词典学习',true],['sentence','自动组句',true],['completion','拼音补全',true],['phraseCompletion','固定短语补全',false],
 ['quality','固定短语初始质量',1,[-10,100]],['short','简拼',true],['correction','拼写纠错',true],['keys','近键纠错',true]]],
 ['模糊音',fuzzy.map((id,i)=>[id,['zh / z、ch / c、sh / s','n / l','r / l','r / y','hu / f','eng / ong','en / eng'][i],false])],
 ['布局与间距',[
 ['border_width','边框宽度',3,[0,20]],['corner_radius','窗口圆角',4,[0,60]],['round_corner','选中项圆角',4,[0,60]],
 ['margin_x','左右留白',12,[0,80]],['margin_y','上下留白',12,[0,80]],['spacing','编码与候选间距',10,[0,60]],['candidate_spacing','候选间距',5,[0,60]],
 ['hilite_padding','高亮内边距',2,[0,30]],['hilite_spacing','序号间距',4,[0,60]],['min_width','最小宽度',160,[0,2000]],
 ['max_width','最大宽度',0,[0,4000],'0 表示不限制。'],['max_height','最大高度',0,[0,4000]],['shadow_radius','阴影半径',0,[0,50]],
 ['shadow_offset_x','阴影水平偏移',4,[-50,50]],['shadow_offset_y','阴影垂直偏移',4,[-50,50]],['align_type','对齐','center',['top','center','bottom']]]],
 ['显示与交互',[
 ['labelFont','序号字体','Microsoft YaHei'],['commentFont','注释字体','Microsoft YaHei'],['labelFormat','序号格式','%s.',['%s.','%s','%s、','[%s]','%s)']],
 ['mark','高亮标记',''],['abbrev','候选缩略长度',0,[0,100]],['hover','悬停行为','none',{none:'无',semi_hilite:'弱高亮',hilite:'选中'}],
 ['preedit','预编辑区','composition',{composition:'输入编码',preview:'上屏预览',preview_all:'全部预览'}],
 ['scroll','滚轮翻页',false],['reverse','靠近底部时反向排列',false],['vertical','竖排文字',false],['ltr','竖排从左至右',false],
 ['wrap','竖排自动换行',false],['fullscreen','全屏候选',false],['notify','显示状态提示',true],['notice','提示时长（毫秒）',1200,[0,20000]],
 ['global','不同程序共享中英文状态',false],['tray','显示任务栏 EIME 图标',true,null,'右键打开快捷菜单，双击进入设置。']]],
 ['应用规则与扩展方案',[
 ['englishApps','默认英文的程序','cmd.exe, conhost.exe','area','多个进程名用英文逗号隔开。'],
 ['inlineApps','强制嵌入拼音的程序','firefox.exe','area','示例　firefox.exe, notepad.exe'],
 ['schemas','附加方案 ID','','area','如 stroke, cangjie5, terra_pinyin。自行安装的方案先放入用户文件夹。'],
 ['extra','Rime 追加补丁','{}','area','JSON 对象，可用 default、weasel、luna 三个键覆盖对应 patch。仅使用你信任的内容。']]]];
const fields=[...base,...expert].flatMap(g=>g[1]);
const defaults=Object.fromEntries(fields.map(([k,label,v])=>[k,v]));
function preferences(){
 let p={...defaults};
 try{Object.assign(p,JSON.parse(state.files['preferences.json']||'{}'))}
 catch{toast('偏好文件无法解析。已使用默认值，可在“数据与备份”恢复。')}
 p.timestamp=!/^keylog_timestamp:\s*false/m.test(state.files['settings.yaml']);
 p.count=state.files['counting.txt'].trim()!=='off';return p;
}
const entries=s=>[...new Set(s.trim().split(/[，,\s]+/).filter(Boolean))];
function validate(p){
 for(const [k,label,v,o] of fields){
   const x=p[k];if(typeof x!==typeof v)throw Error(label+' 的类型不正确。');
   if(typeof v==='number'&&(!Number.isInteger(x)||x<o[0]||x>o[1]))throw Error(label+' 超出范围。');
   if(typeof v==='string'&&(o&&o!=='area'&&!(Array.isArray(o)?o:Object.keys(o)).includes(x)||x.length>(o==='area'?32000:128)))throw Error('请检查“'+label+'”。');
 }
 if(!p.font.trim()||!p.labelFont.trim()||!p.commentFont.trim())throw Error('请填写字体名称。');
 if(p.max_width&&p.max_width<p.min_width)throw Error('最大宽度不能小于最小宽度。');
 if(entries(p.schemas).some(s=>!/^[A-Za-z0-9_-]+$/.test(s)))throw Error('方案 ID 仅支持字母、数字、下划线和短横线。');
 for(const s of entries(p.englishApps+','+p.inlineApps))if(!/^[\w.\-一-龥]+\.exe$/i.test(s))throw Error('无效的程序名“'+s+'”。');
 let patch;
 try{patch=JSON.parse(p.extra)}catch{throw Error('请检查追加补丁的 JSON 格式。')}
 if(!patch||Array.isArray(patch)||typeof patch!=='object'||Object.entries(patch).some(([k,v])=>!['default','weasel','luna'].includes(k)||!v||Array.isArray(v)||typeof v!=='object'))throw Error('补丁只接受 default、weasel 和 luna 对象。');
 return p;
}
function configFiles(p){
 validate(p);
 const opt=JSON.parse(p.extra);
 const cfg={schema_list:[...new Set(['luna_pinyin_simp',...entries(p.schemas)])].map(schema=>({schema})),
  'menu/page_size':p.pageSize,switcher:{hotkeys:[p.hotkey]},'ascii_composer/switch_key':{Shift_L:p.left,Shift_R:p.right}};
 if(p.brackets)cfg['key_binder/bindings/+']=[{when:'paging',accept:'bracketleft',send:'Page_Up'},{when:'has_menu',accept:'bracketright',send:'Page_Down'}];
 const algebra=[...fuzzy.filter(k=>p[k]),...['abbreviation','spelling_correction','key_correction'].filter((k,i)=>p[['short','correction','keys'][i]])];
 const luna={'engine/translators/+':['lua_translator@*eime_count'],'translator/dictionary':'luna_pinyin.extended','translator/user_dict':'luna_pinyin',
 'punctuator/digit_separators':p.digit?',.':'','translator/enable_user_dict':p.learn,'translator/enable_sentence':p.sentence,'translator/enable_completion':p.completion,
 'custom_phrase/enable_completion':p.phraseCompletion,'custom_phrase/initial_quality':p.quality,
 switches:[['ascii_mode',p.ascii,'中文','西文'],['full_shape',p.full,'半角','全角'],['zh_simp',p.simple,'漢字','汉字'],['ascii_punct',p.punct,'。，','．，']].map(([name,on,a,b],i)=>({name,...(on||i===0||i===2?{reset:+on}:{}),states:[a,b]}))};
 if(algebra.length!==3||!p.keys||!p.correction||!p.short)luna['speller/algebra']=algebra.length?{__patch:algebra.map(k=>'pinyin:/'+k)}:[];
 const apps={};
 for(const [group,key] of [['englishApps','ascii_mode'],['inlineApps','inline_preedit']])for(let s of entries(p[group])){s=s.toLowerCase();(apps[s]??={})[key]=true}
 const w={app_options:apps,global_ascii:p.global,show_notifications:p.notify,show_notifications_time:p.notice};
 const styles={color_scheme:'theme',font_point:'fontSize',font_face:'font',horizontal:'horizontal',label_font_face:'labelFont',label_font_point:'labelSize',label_format:'labelFormat',
 comment_font_face:'commentFont',comment_font_point:'commentSize',inline_preedit:'inline',hover_type:'hover',paging_on_scroll:'scroll',vertical_auto_reverse:'reverse',
 vertical_text:'vertical',vertical_text_left_to_right:'ltr',vertical_text_with_wrap:'wrap',fullscreen:'fullscreen',preedit_type:'preedit',display_tray_icon:'tray',mark_text:'mark',candidate_abbreviate_length:'abbrev'};
 for(const k in styles)w['style/'+k]=p[styles[k]];
 for(const [k] of expert[2][1])w['style/layout/'+k]=p[k];
 const yaml=(data,more)=>'patch:\n'+Object.entries({...data,...more}).map(([k,v])=>'  '+JSON.stringify(k)+': '+JSON.stringify(v)).join('\n')+'\n';
 const settings=state.files['settings.yaml'].replace(/^keylog_timestamp:.*$/m,'keylog_timestamp: '+p.timestamp);
 return {'default.custom.yaml':yaml(cfg,opt.default),'luna_pinyin_simp.custom.yaml':yaml(luna,opt.luna),'weasel.custom.yaml':yaml(w,opt.weasel),
  'counting.txt':p.count?'on':'off','settings.yaml':settings,'preferences.json':JSON.stringify(p,null,2)};
}
function editor([k,label,def,opts,hint],p){
 const v=p[k],name=`id="opt-${k}" data-opt="${k}" aria-label="${label}"`;
 let input;
 if(typeof def==='boolean')input=`<input type="checkbox" role="switch" ${name} ${v?'checked':''}>`;
 else if(typeof def==='number')input=`<input type="number" ${name} min="${opts[0]}" max="${opts[1]}" value="${v}">`;
 else if(opts==='area')return `<label class="field">${label}<small>${hint}</small><textarea rows="${k==='extra'?7:2}" spellcheck="false" ${name}>${esc(v)}</textarea></label>`;
 else if(opts)input=`<select ${name}>${(Array.isArray(opts)?opts:Object.keys(opts)).map(key=>`<option value="${key}" ${v===key?'selected':''}>${Array.isArray(opts)?key:opts[key]}</option>`).join('')}</select>`;
 else input=`<input type="text" ${name} value="${esc(v)}">`;
 return `<label class="line"><span>${label}${hint?`<small>${hint}</small>`:''}</span>${input}</label>`;
}
function options(hard){
 const groups=hard?expert:base;
 let p=preferences();
 const data=groups.map(([name,items],i)=>{
   const rows=items.map(a=>editor(a,p)).join('');
   return hard?`<details class="box" ${i?'':'open'}><summary>${name}</summary>${rows}</details>`:`<section class="box"><h2>${name}</h2>${rows}</section>`;
 }).join('');
 page.innerHTML=head(hard?'硬核模式':'输入偏好',hard?'调整拼音规则、交互细节和扩展方案。每次部署前自动备份。':'选择适合自己的输入方式与候选窗口。',
   btn('reset','恢复本页默认','backup')+btn('apply','保存并部署','check','primary'))+`<div class="layout"><div>${data}</div><div class="sticky">
   <div class="box"><div class="row"><h2>候选窗预览</h2><span class="previewtitle">示意</span></div><div class="preview"></div><p id="description"></p>
   <button id="jump">${hard?'返回输入偏好':'更多高级选项'}${icon('right')}</button></div>
   ${info(hard?'额外的方案、词典与 Lua 脚本可放在 EIME 用户文件夹中。修改后点“重新部署”。':'切换横排、修改字号后可在此预览。具体字形与配色以应用后的候选窗为准。')}
   ${hard?btn('directory','打开用户文件夹','folder','outline'):''}</div></div>`;
 function refresh(){
   const dark=['ink','dark_temple','starcraft','steam','solarized_rock','modern_warfare'].includes(p.theme);
   const color=({google:'#3975ce',google_plus:'#dd4b39',aqua:'#047df5',azure:'#2462a5',ink:'#252525',android:'#7bac51',youtube:'#ce2828'})[p.theme]||'#006b59';
   const count=Math.min(p.pageSize,5);
   $('.preview').innerHTML=`<div class="cand" style="background:${dark?'#303634':'white'};color:${dark?'white':'black'};border-color:#dfe3e2;border-width:${p.border_width}px;border-radius:${p.corner_radius}px;font-size:${p.fontSize}pt"><div style="font-size:.76em">ni hao</div>
   <div style="display:${p.horizontal?'flex':'grid'};gap:${p.candidate_spacing}px;padding:0">${['你好','你号','拟好','你','尼'].slice(0,count).map((s,i)=>`<div style="background:${i?'transparent':color};color:${i?'inherit':'white'};border-radius:${p.round_corner}px"><em style="font-size:${p.labelSize}pt">${esc(p.labelFormat.replace('%s',i+1))}</em>${s}</div>`).join('')}</div></div>`;
   $('.cand').style.fontFamily=p.font;
   $('#description').textContent=p.theme+'  ·  '+(p.horizontal?'横排':'竖排')+'  ·  每页 '+p.pageSize+' 个候选';
   $('#apply').disabled=!dirty;
 }
 const read=(el)=>{let k=el.dataset.opt;p[k]=el.type==='checkbox'?el.checked:el.type==='number'?+el.value:el.value};
 for(let el of $$('[data-opt]'))el.oninput=()=>{read(el);setDirty(true);refresh()};
 $('#reset').onclick=()=>{
   for(let el of $$('[data-opt]')){let k=el.dataset.opt;if(k==='timestamp'||k==='count')continue;
     if(el.type==='checkbox')el.checked=defaults[k];else el.value=defaults[k];read(el)}
   setDirty(true);refresh();toast('本页选项已恢复默认，保存后生效。')
 };
 $('#apply').onclick=async()=>{
   const batch=configFiles(p);
   await apply(batch);refresh()
 };
 $('#jump').onclick=()=>go(hard?'options':'expert');
 if(hard)$('#directory').onclick=()=>rpc('folder');
 refresh();
}
