(async()=>{
 const wait=n=>new Promise(resolve=>setTimeout(resolve,n));
 async function saved(){
  const until=Date.now()+30000;
  while(!$('#busy').hidden&&Date.now()<until)await wait(80);
  await wait(150);
  if(dirty||!$('#busy').hidden)throw Error($('#snack').textContent||'save failed');
 }
 const fire=(k,v)=>{let el=$('#opt-'+k);if(el.type==='checkbox')el.checked=v;else el.value=v;el.dispatchEvent(new Event('input'))};
 const assert=(condition,message)=>{if(!condition)throw Error(message)};
 try {
   await go('storage');
   assert($$('.disk-row').length===19,'storage rows');
   assert($('#usageTotal').textContent.length>2,'usage total');
   $('#physical').click();
   assert($('#physical').getAttribute('aria-pressed')==='true' && $('#usageTotal').textContent!=='0 B','allocated display');
   $('#logical').click();
   $('#diskFilter').value='时间戳';$('#diskFilter').dispatchEvent(new Event('input'));
   assert($$('.disk-row').length===1,'disk filter');
   $('.disk-row summary').click();
   assert($('.file-row')?.textContent.includes('.times'),'file drilldown');
   await go('dict');
   for(const [tab,text,code] of [['learn','春日来信','chun ri lai xin'],['fixed','EIME 测试短语','eimetest']]){
     $('#'+tab).click();$('#add').click();
     $('#text').value=text;$('#code').value=code;$('#editor').requestSubmit();
     assert(!modal.open,'add '+text);
   }
   $('#apply').click();await saved();
   assert(state.files['custom_phrase.txt'].includes('eimetest'),'phrase lost');
   await go('options');
   fire('pageSize',7);fire('horizontal',true);fire('right','commit_code');fire('theme','azure');
   $('#apply').click();await saved();
   await go('expert');fire('n_l_bufen',true);fire('margin_x',21);
   fire('extra','{"weasel":{"style/layout/margin_y":17}}');
   $('#apply').click();await saved();
   await go('stats'); for(let i=0;i<60&&!$('iframe').contentDocument?.querySelector('#dagsvg .hit');i++)await wait(100);
   const f=$('iframe').contentDocument,g=id=>f.getElementById(id);
   assert(f.querySelectorAll('#dagsvg .hit').length===120,'day points '+f.querySelectorAll('#dagsvg .hit').length+' '+f.body.innerText.slice(0,400));
   assert(f.querySelectorAll('#dagsvg [id^="week-"]').length===7,'weekly gradients');
   assert(f.querySelectorAll('.pane-dagg .week-key b').length===7,'weekday legend');
   g('dWdChk').click();await wait(200);
   assert(!f.querySelector('#dagsvg .weekday-fill')&&f.querySelector('.pane-dagg .week-key').hidden,'week colors off');
   g('dWdChk').click();await wait(200);
   assert(f.querySelector('#dagsvg .weekday-fill'),'weekday fill restored');
   assert(f.querySelector('#hsvg rect[fill="#3e64b4"]')&&f.querySelector('#hsvg rect[fill="#c15a21"]'),'bar palette');
   g('s-min').click();await wait(350);
   assert(f.querySelector('#minsvg polyline')?.getAttribute('stroke')==='#c15a21','minute line');
   assert(f.querySelector('#hsvg .hhit'),'histogram');
   assert(f.querySelectorAll('#matrix button').length===168,'activity matrix');
   g('rhythmMetric').value='keys';g('rhythmMetric').dispatchEvent(new Event('change'));
   assert(f.querySelector('#hourDetail [data-day]'),'activity drill down');
   const pt=f.querySelector('#minsvg .hit');
   pt.dispatchEvent(new MouseEvent('mouseover',{bubbles:true,clientX:310,clientY:250}));
   assert(g('tt').querySelectorAll('.point-metrics strong').length===2,'tooltip metrics');
   pt.dispatchEvent(new MouseEvent('click',{bubbles:true}));
   for(let i=0;i<80&&!f.querySelector('.key-group kbd');i++)await wait(75);
   assert(g('recordedKeys').textContent.includes('nihao')&&g('recordedKeys').textContent.includes('空格'),'point keys');
   assert(!g('recordedTimes').textContent&&!f.querySelector('.timing-detail').open,'timestamps collapsed');
   f.querySelector('.timing-detail summary').click();await wait(400);
   assert(/\d\d:\d\d:\d\d\.\d{3}/.test(g('recordedTimes').textContent),'lazy millisecond details');
   g('klPanelClose').click();
   const initial=g('bmInput').value;
   await g('update').onclick();assert(g('bmInput').value===initial,'refresh keeps group width');
   g('setOpen').click();g('capture').click();g('minute_width').value=15;
   g('save').click();await saved();
   assert(state.files['settings.yaml'].includes('minute_width: 15'),'chart save '+g('message').textContent);
   await rpc('shot',{name:'test-success'});
 }catch(e){document.body.innerText=String(e)+'\n'+e.stack+'\n'+$('#snack')?.textContent;await rpc('shot',{name:'test-failure'})}
 await rpc('finish')
})();
