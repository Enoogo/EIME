(async()=>{
 const wait=n=>new Promise(resolve=>setTimeout(resolve,n));
 const shot=async name=>{await wait(400);await rpc('shot',{name})};
 try{
    state.running=true;await overview();await shot('overview');
    await go('dict');await shot('dictionary');
    $('#add').click();$('#text').value='春日来信';$('#code').value='chun ri lai xin';await shot('editor');modal.close();
    await go('options');await shot('options');
    await go('expert');await shot('expert');
    await go('backup');await shot('backup');
    await go('stats');await wait(1200);
    const f=$('iframe').contentDocument;const g=id=>f.getElementById(id);
    if(!f.querySelector('#dagsvg .hit'))throw Error('no day chart '+g('messageRange').textContent);
    await shot('stats');
    g('s-min').click();g('bmInput').value=3;g('bmApply').click();g('mAvgChk').click();await shot('minute');
    f.querySelector('.histsec').scrollIntoView();await shot('histogram');
    g('daily').open=true;g('daily').scrollIntoView();await shot('details');
    g('setOpen').click();await shot('chart-settings');g('cancel').click();
    f.querySelector('.tabs').scrollIntoView();f.querySelector('#minsvg .hit').dispatchEvent(new MouseEvent('click',{bubbles:true}));await shot('timing');
 }catch(e){document.body.innerText=e.stack;await shot('failure')}
 await rpc('finish')
})();
