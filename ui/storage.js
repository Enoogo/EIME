'use strict';
function diskSize(bytes) {
 if(!Number.isFinite(bytes)||bytes<0)return '—';
 if(bytes<1024)return fmt(bytes)+' B';
 const n=Math.min(4,Math.floor(Math.log(bytes)/Math.log(1024)));
 return (bytes/1024**n).toLocaleString('zh-CN',{maximumFractionDigits:2})+' '+['B','KB','MB','GB','TB'][n];
}
const diskGroups=[
 ['词库与方案','#465f9c','dict'],['输入记录','#ba602b','stats'],['备份与同步','#197461','backup'],
 ['缓存与日志','#866494','folder'],['程序文件','#57665f','storage']
];
let diskRequest=0;
async function storageView(filter='',kind='全部',order='size',basis='logical',cached=null) {
 const seq=++diskRequest;
 const heading=head('存储空间','查看各类文件的保存位置，展开分类可找到占用较大的文件。',btn('scanDisk','重新扫描','refresh','tonal'));
 page.innerHTML=heading+'<section class="box empty">正在读取本机文件大小…</section>';
 $('#scanDisk').disabled=true;
 let report;
 try{report=cached||await rpc('storage')}catch(e){
   if(current!=='storage'||seq!==diskRequest)return;
   page.innerHTML=heading+info('扫描未完成。'+esc(e.message));
   $('#scanDisk').onclick=()=>storageView();return;
 }
 if(current!=='storage'||seq!==diskRequest)return;
 const allocated=basis==='physical';
 const value=item=>allocated?item.allocated:item.size;
 const user=allocated?report.userAllocated:report.user;
 const program=allocated?report.programAllocated:report.program;
 const groups=diskGroups.map(([group,color,ic])=>({
   group,color,ic,items:report.groups.filter(row=>row.group===group),
   size:report.groups.filter(row=>row.group===group).reduce((acc,row)=>acc+value(row),0)
 }));
 const personal=groups.slice(0,-1),percent=n=>user?100*n/user:0;
 const button=(location,action,help,ic)=>`<button class="icon" data-location="${location.id}" data-action="${action}" aria-label="${help}" title="${help}">${icon(ic)}</button>`;
 const actions=location=>`<div class="disk-actions">${button(location,'copy','复制路径','copy')}${button(location,'open',location.file?'在文件夹中定位':'打开文件夹','folder')}</div>`;
 page.innerHTML=heading+`<section class="disk-hero box">
  <div class="disk-totals"><div><span>个人数据</span><strong id="usageTotal" title="${fmt(user)} 字节">${diskSize(user)}</strong><small>${fmt(report.files)} 个文件 · ${allocated?'磁盘占用':'文件大小'}</small></div>
  <div><span>当前版本程序</span><strong title="${fmt(program)} 字节">${diskSize(program)}</strong><small>单独计算 · ${allocated?'磁盘占用':'文件大小'}</small></div>
  <div class="disk-date"><div class="tabs" role="group" aria-label="空间口径"><button id="logical" aria-pressed="${!allocated}" class="${allocated?'':'active'}">文件大小</button><button id="physical" aria-pressed="${allocated}" class="${allocated?'active':''}">磁盘占用</button></div><small>扫描于 ${esc(report.scanned)}</small></div></div>
  <div class="disk-bar" aria-hidden="true">${personal.map(g=>`<span style="width:${percent(g.size)}%;background:${g.color}"></span>`).join('')}</div>
  <div class="disk-legend">${personal.map(g=>`<button data-group="${g.group}" title="仅显示${g.group}"><b style="background:${g.color}"></b>${g.group} <strong>${diskSize(g.size)}</strong></button>`).join('')}</div>
 </section>
 ${allocated&&report.unavailable?info('有 '+fmt(report.unavailable)+' 个文件暂时无法取得分配空间。合计仅包含已返回的数值。'):''}
 ${report.skipped?info('已跳过 '+fmt(report.skipped)+' 个链接或当前不可读取的项目。以下为已读取文件的合计。'):''}
 <div class="tools disk-tools"><label class="search">${icon('search')}<input id="diskFilter" type="search" placeholder="搜索名称或路径" aria-label="搜索名称或路径" value="${esc(filter)}"></label>
 <div class="spacer"></div><select id="diskKind" aria-label="文件分类">${['全部',...groups.map(g=>g.group)].map(name=>`<option>${name}</option>`).join('')}</select>
 <select id="diskOrder" aria-label="排列顺序"><option value="size">按大小排列</option><option value="category">按分类排列</option></select></div>
 <section id="diskRows" class="box"></section>
 ${info('文件大小按正文长度计算，磁盘占用按 Windows 返回的已分配字节计算。两者可能因文件系统、压缩或硬链接而不同。1 KB 为 1024 字节。仅统计 EIME 管理的文件，不扫描所关联的旧输入法目录。缓存和日志的大小可能随运行变化。')}`;
 const kindEl=$('#diskKind'),orderEl=$('#diskOrder'),input=$('#diskFilter'),host=$('#diskRows');
 kindEl.value=kind;orderEl.value=order;
 function render() {
  const text=input.value.trim().toLowerCase();
  const items=groups.flatMap(g=>g.items.map(item=>({...item,ic:g.ic,color:g.color}))).filter(b=>
   (kindEl.value==='全部'||kindEl.value===b.group)&&[b.title,b.group,b.description,b.location.path,...b.largest.map(file=>file.path)].some(v=>v.toLowerCase().includes(text)));
  if(orderEl.value==='size')items.sort((x,y)=>value(y)-value(x));
  let last='';
  host.innerHTML=items.map(b=>{
    const group=orderEl.value==='category'&&last!==b.group?`<h3 class="disk-group">${b.group}</h3>`:'';
    last=b.group;
    return group+`<div class="disk-row">
    <details><summary><span class="disk-dot" style="--swatch:${b.color}">${icon(b.ic)}</span>
    <span class="disk-title"><b>${esc(b.title)}</b><small>${fmt(b.count)} 个文件 · ${b.group}</small><span class="disk-path" title="${esc(b.location.path)}">${esc(b.location.path)}</span></span>
    <strong class="disk-size" title="${fmt(value(b))} 字节">${diskSize(value(b))}</strong>${icon('right')}</summary>
    <div class="disk-body"><p>${esc(b.description)}　·　文件大小 ${fmt(b.size)} 字节　·　磁盘占用 ${fmt(b.allocated)} 字节${b.unavailable?'（部分可读）':''}${b.skipped?'　·　部分项目未读取':''}</p>
    <div class="disk-full">${esc(b.location.path)}</div>
    ${b.count?`<small>${b.count>20?'按文件大小列出前 20 项':'文件明细'}</small>`:'<small>尚无文件</small>'}
    ${b.largest.map(file=>`<div class="file-row"><span title="${esc(file.path)}">${esc(file.path)}</span><b title="文件大小 ${fmt(file.size)} 字节，磁盘占用 ${diskSize(file.allocated)}">${diskSize(value(file))}</b>${actions(file)}</div>`).join('')}
    </div></details>${actions(b.location)}</div>`;
  }).join('')||'<p class="empty">没有匹配的项目，请调整分类或关键词。</p>';
 }
 input.oninput=render;kindEl.onchange=render;orderEl.onchange=render;
 for(const b of $$('[data-group]',page))b.onclick=()=>{kindEl.value=kindEl.value===b.dataset.group?'全部':b.dataset.group;render()};
 host.onclick=async e=>{
   const b=e.target.closest('[data-location]');if(!b)return;
   const {action,location:id}=b.dataset;
   await rpc('location',{action,id});
   if(action==='copy')toast('路径已复制');
 };
 $('#scanDisk').onclick=()=>storageView(input.value,kindEl.value,orderEl.value,basis);
 for(const metric of ['logical','physical'])$('#'+metric).onclick=()=>{
  if(basis!==metric)storageView(input.value,kindEl.value,orderEl.value,metric,report)
 };
 render();
}
