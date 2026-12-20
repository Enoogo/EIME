'use strict';
const $=id=>document.getElementById(id);
const fmt=n=>Number(n).toLocaleString('zh-CN');
const date=s=>s.slice(0,4)+'-'+s.slice(4,6)+'-'+s.slice(6,8);
const compact=s=>s.replaceAll('-','');
// Sunday is index 0 in Date.getDay(). The visual sequence starts on Monday.
window.WEEKDAY_COLORS=['#efdffc','#ffdfdc','#ffe5cd','#fff1bd','#d5f1dc','#d3f3f1','#dce9ff'];
window.WEEKDAY_MARKS=['#9255bd','#cf4944','#e47c32','#d29c00','#34945a','#118c90','#457ad4'];
(async()=>{
 const s=await parent.rpc('stats');
 function reviewStatus(){
    const enabled=parent.reviewEnabled();
    $('reviewState').textContent=parent.countEnabled()?(enabled?'中文选词明细已开启 · 单击折线点查看拼音与选词键':'单击折线点查看按键明细 · 新的中文选词记录未开启'):'统计已暂停。可在输入偏好中重新开启。';
    $('reviewToggle').hidden=!parent.countEnabled()&&!enabled;
    $('reviewToggle').textContent=enabled?'停止记录':'开启选词明细';
 }
 $('reviewToggle').onclick=async()=>{await parent.toggleReview();reviewStatus()};
 reviewStatus();
 window.CHART_CONFIG=s.settings;
 function showTotals(){
 const today=s.days.find(r=>r[0]===s.today)||['',0,0];
 const total=i=>s.days.reduce((sum,r)=>sum+r[i],0);
 document.querySelector('time').textContent='更新于 '+new Date().toLocaleTimeString('zh-CN',{hour12:false});
 document.querySelector('.cards').innerHTML=[['今日上屏',today[1],'字'],['记录天数',s.days.length,'天'],['累计上屏',total(1),'字'],['累计按键',total(2),'次'],['分钟记录',s.minutes.length,'条']].map(([k,v,u])=>`<div class="card"><div class="k">${k}</div><div class="v">${fmt(v)} <small>${u}</small></div></div>`).join('');
 $('since').textContent=s.days.length?'统计始于 '+date(s.days[0][0]):'开始使用 EIME 或在“数据与备份”中导入旧记录。';
 document.querySelector('summary span').textContent=s.days.length+' 天';
 document.querySelector('tbody').innerHTML=s.days.slice().reverse().map(([d,w,k])=>`<tr><td>${date(d)}</td><td>${fmt(w)}</td><td>${fmt(k)}</td></tr>`).join('');
 }
 showTotals();
 let first=date(s.minutes[0]?.[0]||s.today),last=date(s.minutes.at(-1)?.[0]||s.today);
 let points=s.minutes;
 function range(reset){
    if(reset){$('from').value=first;$('to').value=last}
    const a=compact($('from').value),b=compact($('to').value);
    if(!a||!b||a>b){$('messageRange').textContent='请选择正确的起止日期。';return}
    points=s.minutes.filter(r=>r[0]>=a && r[0]<=b+'2359');
    rhythm(points);
    window.refreshRange?.();
 }
 window.currentPoints=(minute,width)=>{
   $('messageRange').textContent='';
   if(!points.length||!minute)return points;
   const end=new Date(date(points.at(-1)[0])+'T00:00:00');
   // Bound the DOM for a dense minute view. Earlier days remain accessible via the date range.
   end.setDate(end.getDate()-Math.max(1,Math.floor(14400/Math.ceil(1440/width)))+1);
   const key=String(end.getFullYear())+String(end.getMonth()+1).padStart(2,'0')+String(end.getDate()).padStart(2,'0');
   if(points[0][0]<key){
     $('messageRange').textContent='为保持流畅，仅显示 '+date(key)+' 起的分钟数据。调整结束日期可看更早记录。';
     return points.filter(r=>r[0]>=key);
   }
   return points;
 };
 $('range').onclick=()=>range(false);$('all').onclick=()=>range(true);
 $('update').onclick=async()=>{
   const latest=await parent.rpc('stats');
   s.days=latest.days; s.minutes=latest.minutes; s.today=latest.today;
   const end=date(s.minutes.at(-1)?.[0]||s.today);
   if($('to').value===last)$('to').value=end;
   if($('from').value===first)$('from').value=date(s.minutes[0]?.[0]||s.today);
   first=date(s.minutes[0]?.[0]||s.today);last=end;
   showTotals();range(false);
 };
 function csv(minutes){
   const rows=minutes?s.minutes:s.days;
   const lines=rows.map(([k,w,n])=>[date(k)+(minutes?' '+k.slice(8,10)+':'+k.slice(10):''),w,n].join(','));
   parent.rpc('export',{name:minutes?'minutes.csv':'daily.csv',source:['日期,上屏字数,按键次数',...lines].join('\r\n')});
 }
 $('exportDays').onclick=()=>csv(false);$('exportMins').onclick=()=>csv(true);
 range(true);
 window.drawUsage();
})().catch(err=>{$('messageRange').textContent=err.message});
