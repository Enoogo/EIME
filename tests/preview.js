(async()=>{
 const wait=n=>new Promise(resolve=>setTimeout(resolve,n));
 async function ready(check,label){
    const deadline=Date.now()+15000;
    while(!check()){
       if(Date.now()>deadline)throw Error('Preview timeout: '+label);
       await wait(100);
    }
 }
 const shot=async name=>{await wait(400);await rpc('shot',{name})};
 try{
    await ready(()=>state&&document.querySelector('nav button'),'settings');
    state.running=true;await overview();await shot('overview');
    await go('dict');await shot('dictionary');
    $('#add').click();$('#text').value='春日来信';$('#code').value='chun ri lai xin';await shot('editor');modal.close();
    await go('options');await shot('options');
    await go('expert');await shot('expert');
    await go('backup');await shot('backup');
    await go('storage');await shot('storage');
    $('#physical').click();
    $('#diskFilter').value='时间戳';$('#diskFilter').dispatchEvent(new Event('input'));
    $('.disk-row summary').click();await shot('storage-files');
    await go('stats');
    await ready(()=>$('iframe')?.contentDocument?.querySelector('#dagsvg .hit'),'daily chart');
    const f=$('iframe').contentDocument;const g=id=>f.getElementById(id);
    await shot('stats');
    g('s-min').click();await ready(()=>f.querySelector('#minsvg .hit'),'minute chart');g('bmInput').value=3;g('bmApply').click();g('mAvgChk').click();await shot('minute');
    f.querySelector('.histsec').scrollIntoView();await shot('histogram');
    f.querySelector('.rhythm').scrollIntoView({block:'center'});await shot('rhythm');
    g('daily').open=true;g('daily').scrollIntoView();await shot('details');
    g('setOpen').click();await shot('chart-settings');g('cancel').click();
    f.querySelector('.tabs').scrollIntoView();
    const pts=f.querySelectorAll('#minsvg .hit');
    const point=pts[pts.length-24];
    const r=point.getBoundingClientRect();
    point.dispatchEvent(new MouseEvent('mouseover',{bubbles:true,clientX:r.x,clientY:r.y}));await shot('hover');
    point.dispatchEvent(new MouseEvent('click',{bubbles:true}));await ready(()=>f.querySelector('#recordedKeys .key-group'),'selections');await shot('point');
    f.querySelector('.timing-detail summary').click();await ready(()=>f.querySelector('#recordedTimes .point-times'),'timestamps');await shot('timing');
 }catch(e){document.body.innerText=e.stack;await shot('failure')}
 await rpc('finish')
})();
