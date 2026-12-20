/* Local activity matrix. It aggregates all available minute rows in the date range.
   It is independent of the line chart's threshold, group width and drawing limit. */
function rhythm(rows) {
 const days=['周一','周二','周三','周四','周五','周六','周日'];
 const cells=Array.from({length:168},()=>({words:0,keys:0,minutes:0,dates:new Map()}));
 const weekdays=new Map();
 let active=0;
 for(const [stamp,w,k] of rows){
   const d=stamp.slice(0,8);
   if(!weekdays.has(d))weekdays.set(d,(new Date(date(d)+'T12:00:00').getDay()+6)%7);
   const c=cells[weekdays.get(d)*24+Number(stamp.slice(8,10))];
   c.words+=w;c.keys+=k;
   if(w||k){active++;c.minutes++}
   const pair=c.dates.get(d)||[0,0];pair[0]+=w;pair[1]+=k;c.dates.set(d,pair)
 }
 const grid=$('matrix'),detail=$('hourDetail');
 $('activity').textContent=fmt(active)+' 个活跃分钟';
 function draw(){
   const mode=$('rhythmMetric').value;
   const title={words:'上屏字数',keys:'按键次数',minutes:'活跃分钟'}[mode];
   const max=Math.max(...cells.map(c=>c[mode]),0);
   const peak=cells.findIndex(c=>c[mode]===max);
   const label=i=>days[Math.floor(i/24)]+' '+String(i%24).padStart(2,'0')+':00 – '+String(i%24).padStart(2,'0')+':59';
   let markup='<span></span>'+Array.from({length:24},(_,h)=>'<small>'+(h%3===0?h:'')+'</small>').join('');
   for(const [i,c] of cells.entries()){
     if(i%24===0)markup+='<small>'+days[i/24]+'</small>';
     const alpha=max&&c[mode]>0?0.14+0.86*Math.sqrt(c[mode]/max):0;
     const description=label(i)+'　'+title+' '+fmt(c[mode]);
     markup+=`<button type="button" data-index="${i}" aria-label="${description}" title="${description}" style="--intensity:${alpha}"></button>`;
   }
   grid.innerHTML=markup;
   function select(i){
     grid.querySelector('.current')?.classList.remove('current');
     grid.querySelector('[data-index="'+i+'"]').classList.add('current');
     const c=cells[i];
     const top=Array.from(c.dates).sort((a,b)=>b[1][0]-a[1][0]).slice(0,3);
     detail.innerHTML=`<div><strong>${label(i)}</strong>　${fmt(c.words)} 字　${fmt(c.keys)} 键　${fmt(c.minutes)} 活跃分钟</div>`+
       (top.length?'查看当天 '+top.map(([d])=>`<button data-day="${d}">${date(d)}</button>`).join(''):'暂无该时段的分钟记录');
     for(const b of detail.querySelectorAll('button'))b.onclick=()=>{
        $('from').value=$('to').value=date(b.dataset.day);
        $('range').click();$('s-min').click();
        document.querySelector('.tabs').scrollIntoView({block:'start'});
     };
   }
   for(const b of grid.querySelectorAll('button')){
     b.onclick=()=>select(+b.dataset.index);
     b.onkeydown=e=>{
       const offset=({ArrowLeft:-1,ArrowRight:1,ArrowUp:-24,ArrowDown:24})[e.key];
       if(!offset)return;
       e.preventDefault();
       const target=grid.querySelector('[data-index="'+(+b.dataset.index+offset)+'"]');
       if(target){target.focus();target.click()}
     };
   }
   if(peak>=0)select(peak);else detail.textContent='暂无记录';
 }
 $('rhythmMetric').onchange=draw;draw()
}
