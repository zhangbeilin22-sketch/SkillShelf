'use strict';
const $=q=>document.querySelector(q);
const $$=q=>Array.from(document.querySelectorAll(q));
const escape=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const ico=(name,size=18)=>`<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round">${icons[name]||icons.box}</svg>`;
$$('[data-icon]').forEach(e=>e.outerHTML=ico(e.dataset.icon));
const dialog=$('#dialog'), search=$('#search'), scrollBox=$('#scroll');
const kindLabel={user:'个人安装',plugin:'插件技能',system:'系统内置',project:'项目技能'};
const navItems=[['home','已安装技能','layers'],['star','我的收藏','star'],['project','项目技能','folder-kanban'],['trash','回收站','trash-2']];
const sorts=[['default','默认排序','arrow-down-wide-narrow'],['az','名称 A → Z','arrow-down-a-z'],['za','名称 Z → A','arrow-up-a-z'],['date','最近更新','clock-3']];
let data, page='home', tab='all', order='default', list=[], modal=null, busy=false, noticeTimer;
const tasks=new Map();
let seq=0;
const host=window.chrome?.webview;
function call(action,value='',confirm=false){
  return new Promise((resolve,reject)=>{
    if(!host) return reject(Error('请通过 SkillShelf.exe 启动。'));
    const id=++seq;
    tasks.set(id,{resolve,reject});
    host.postMessage({id,action,value,confirm});
  });
}
host?.addEventListener('message',e=>{
  const {id,result,error}=e.data;
  const t=tasks.get(id);
  tasks.delete(id);
  if(t) error?t.reject(Error(error)):t.resolve(result);
});
function notify(message,type='ok',undo=''){
  clearTimeout(noticeTimer);
  const bar=$('#toast');
  if(dialog.open && type==='error'){
    $('#modal-error').textContent=message;
    return;
  }
  bar.className=type;
  bar.innerHTML=ico(type==='ok'?'circle-check':'circle-alert',19)+`<span>${escape(message)}</span>`+
    (undo?`<button data-op="undo" data-id="${escape(undo)}">撤销</button>`:'');
  bar.hidden=false;
  noticeTimer=setTimeout(()=>bar.hidden=true,undo||type==='error'?5500:2300);
}
function digest(text){
  let h=2166136261;
  for(let i=0;i<text.length;i++) h=Math.imul(h^text.charCodeAt(i),16777619);
  return (h>>>0).toString(36);
}
function summarize(s){
  const entry=summaries[s.name.toLowerCase()];
  return entry && entry[0]?.includes(digest(s.description)) ? entry[1] : s.description;
}
const types=[
  [/portrait|avatar|faceswap/,'scan-face','violet'],
  [/workflow|pipeline/,'workflow','mint'],
  [/clapper|movie|shotlist/,'clapperboard','blue'],
  [/prompt/,'wand-sparkles','orange'],
  [/video-replace/,'replace','rose'],[/wallpaper-workflow/,'film','cyan'],[/wallpaper/,'image','indigo'],
  [/writer|writing-plans/,'pen-tool','pink'],[/playwright/,'panels-top-left','mint'],
  [/calendar/,'calendar-days','blue'],[/chat/,'messages-square','mint'],[/mail/,'mail','orange'],
  [/docx|documents|write-page/,'file-text','blue'],[/wiki|drive/,'book-open','orange'],
  [/shared|collaboration|contact|agents|team/,'users','violet'],
  [/meeting|minutes|speech-to-text/,'mic','cyan'],[/tag|todo|event/,'list-checks','indigo'],
  [/dingtalk|coze/,'bot','blue'],[/figma|design|canva/,'shapes','violet'],[/gsap/,'waypoints','mint'],
  [/image|flux|comfy|bfl/,'image-plus','rose'],[/audio|sound|music|speech|tts/,'audio-lines','pink'],
  [/remotion|video|hyperframes|h3|runway|pika|animation|seedance/,'video','blue'],
  [/pet|skill-creator|create/,'sparkles','orange'],[/installer|download/,'download','cyan'],
  [/3d|threejs/,'box','indigo'],[/slide|presentation/,'presentation','orange'],[/pdf/,'file-text','rose'],
  [/excel|spreadsheet|analytics|budget/,'table-2','mint'],[/python|code|terminal|cli/,'square-terminal','indigo'],
  [/review|troubleshoot|debug/,'bug','orange'],[/template|document/,'files','blue'],[/git/,'git-branch','rose'],
  [/plan|brainstorm/,'lightbulb','orange'],[/web|sites|browser/,'globe','cyan'],
  [/test|verification/,'clipboard-check','mint'],[/skill|plugin/,'puzzle','violet']
];
function avatar(s){
  const slug=s.name.toLowerCase();
  const [,icon,color]=types.find(([r])=>r.test(slug))||[null,'blocks',['blue','violet','cyan','mint','orange'][slug.length%5]];
  return `<span class="avatar ${color}">${ico(icon,24)}</span>`;
}
function sourceIcon(name){
  const brands={
    'Codex':'<svg viewBox="0 0 24 24" width="19" height="19" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linejoin="round" stroke-linecap="round"><path d="M7 19.5H5a4.2 4.2 0 0 1-3.6-6.3 5.6 5.6 0 0 1 3-6.5 7.4 7.4 0 0 1 13.5 0 5.3 5.3 0 0 1 4.2 6 4.7 4.7 0 0 1-4.2 6.8z"/><path d="m7.5 10 2.5 2.5L7.5 15m5 0h4"/></svg>',
    'Claude Code':'<svg viewBox="0 0 24 24" width="19" height="19" stroke="#da7045" stroke-width="2.45" stroke-linecap="round">'+Array.from({length:12},(_,i)=>`<path d="M12 12V2.3" transform="rotate(${i*30+6} 12 12)"/>`).join('')+'</svg>',
    'VS Code':'<svg width="19" height="19" viewBox="0 0 24 24" fill="#1b94e5"><path d="M17.2 1 6.6 10 3 7.2.6 8.6v6.8L3 17l3.6-3L17 23l6-2.4V3.4zM3.5 13.5v-3L5 12zm6-1.5L17 6.5v11z"/></svg>',
    'Agents':`<span class="purple">${ico('users',19)}</span>`
  };
  return brands[name]||ico('box',19);
}
function apply(state){
  data=state;
  for(const s of [...data.skills,...data.trash]){
    s.summary=summarize(s);
    s.query=[s.name,s.summary,s.description,s.origin,s.path,s.source,...(s.aliases||[])].join(' ').toLowerCase();
  }
  const global=data.skills.filter(s=>s.kind!=='project');
  const src=[...new Set(global.map(s=>s.source))];
  if(page.startsWith('source:')&&!src.includes(page.slice(7))) { page='home'; tab='all'; }
  $('#status').innerHTML=`<span class="dot ${data.warnings.length?'warn':''}"></span>${data.warnings.length?'扫描有 '+data.warnings.length+' 条提示':'上次扫描　'+escape(data.time)}`;
  $('#status').title=data.warnings.length?'点击扫描目录查看详情':'本地扫描已完成';
  render();
}
function favorite(s){return data.prefs.stars.includes(s.path)}
function subset(key){
  if(key==='trash') return data.trash;
  if(key==='star') return data.skills.filter(favorite);
  if(key==='project') return data.skills.filter(s=>s.kind==='project');
  return data.skills.filter(s=>s.kind!=='project' && (key==='home'||s.source===key.slice(7)));
}
function navButton(key,label,icon){
  const count=subset(key).length;
  return `<button data-page="${escape(key)}" class="nav ${key===page?'active':''}" aria-current="${key===page?'page':'false'}">
     ${icon}<span>${escape(label)}</span><small>${count}</small></button>`;
}
function render(reset=false){
  const here=navItems.find(n=>n[0]===page);
  const installed=subset('home');
  const sources=[...new Set(installed.map(s=>s.source))];
  $('#navigation').innerHTML=navItems.map(([k,l,i])=>navButton(k,l,ico(i,19))).join('');
  $('#sources').innerHTML=sources.map(source=>navButton('source:'+source,source,sourceIcon(source))).join('');
  $('#title').textContent=here?here[1]:page.slice(7);
  const all=subset(page);
  $('#total').textContent=all.length;
  const trash=page==='trash';
  const project=page==='project';
  const keys=project ? [...new Set(all.map(s=>s.source))] : Object.keys(kindLabel);
  const matches=(s,k)=>k==='all'||(project?s.source===k:s.kind===k);
  const terms=search.value.toLowerCase().trim().split(/\s+/).filter(Boolean);
  const found=all.filter(s=>terms.every(q=>s.query.includes(q)));
  list=found.filter(s=>matches(s,tab));
  if(order==='date') list.sort((a,b)=>(b.date||b.edited).localeCompare(a.date||a.edited));
  else if(order!=='default') list.sort((a,b)=>(order==='az'?1:-1)*a.name.localeCompare(b.name,'zh-CN',{numeric:true}));
  else {
    const query=terms.join(' ');
    const rank=s=>{
      const name=s.name.toLowerCase();
      const match=!query||name===query?0:name.startsWith(query)?1:name.includes(query)?2:3;
      return match*10+(trash?0:['user','plugin','system','project'].indexOf(s.kind));
    };
    list.sort((a,b)=>rank(a)-rank(b));
  }
  const visibleKeys=keys.filter(k=>all.some(s=>matches(s,k)));
  if(tab!=='all'&&!visibleKeys.includes(tab)) { tab='all'; return render(reset); }
  $('#tabs').innerHTML=['all',...visibleKeys].map(k=>{
    const label=k==='all' ? (trash?'全部已删除':'全部') : kindLabel[k]||k;
    return `<button data-tab="${escape(k)}" class="${tab===k?'current':''}" aria-pressed="${k===tab}">${escape(label)}${k==='all'?'':'<span>'+found.filter(s=>matches(s,k)).length+'</span>'}</button>`;
  }).join('');
  const names=new Set(list.map(s=>s.name.toLowerCase())).size;
  const shared=list.reduce((a,s)=>a+(s.aliases?.length||0),0);
  $('#count').innerHTML=terms.length||tab!=='all'?`找到 ${list.length} 项`:
    trash?'可恢复至原位置':`<button data-op="stats" title="查看统计方式">${names} 个不同名称 ${ico('info',15)}</button>`;
  $('#count').dataset.shared=shared;
  search.closest('.search').classList.toggle('filled',!!search.value);
  $('[data-op="clear"]').hidden=!search.value;
  const choice=sorts.find(a=>a[0]===order);
  $('#order').innerHTML=ico(choice[2],17)+choice[1]+ico('chevron-down',15);
  $$('.switch button').forEach(b=>{b.classList.toggle('active',b.dataset.op===data.prefs.view); b.setAttribute('aria-pressed',b.dataset.op===data.prefs.view)});
  const catalog=$('#catalog');
  catalog.className=data.prefs.view;
  const y=reset?0:scrollBox.scrollTop;
  catalog.innerHTML=list.length?list.map((s,i)=>card(s,i,trash)).join(''):empty(terms.length>0||tab!=='all');
  scrollBox.scrollTop=y;
}
function action(op,icon,label,style=''){
  return `<button data-op="${op}" class="mini ${style}" title="${label}" aria-label="${label}">${ico(icon,17)}</button>`;
}
function badge(s){
  let origin=s.origin;
  if(s.kind==='plugin') origin=origin.split(' · ')[0];
  if(s.kind==='user') origin=s.aliases?.length?'共享技能':'个人安装';
  if(s.kind==='project') return escape(origin);
  return `${escape(s.source)}<b>·</b>${escape(origin)}`;
}
function card(s,i,trash){
  const extra=s.kind==='plugin'&&s.origin.includes(' · ')?s.origin.split(' · ').pop():'';
  return `<article data-i="${i}" class="card">
    ${avatar(s)}
    <div class="identity">
      <button class="name ${s.name.length>=24?'long':'short'}" data-op="detail" title="${escape(s.name+'\n'+s.path)}">${escape(s.name)}</button>
      <div class="meta" title="${escape(s.path)}">${badge(s)}${extra?'<span class="version"> · '+escape(extra)+'</span>':''}</div>
    </div>
    ${trash?'':action('favorite','star',favorite(s)?'取消收藏':'收藏',favorite(s)?'favorite saved':'favorite')}
    <p class="summary" title="${escape(s.summary)}">${escape(s.summary)}</p>
    <div class="card-actions">
      ${trash?`<button data-op="restore" class="copy">${ico('archive-restore',16)}恢复</button><time>${escape(s.date.slice(0,16))}</time>`:
      `<button data-op="copy" class="copy" title="复制包含绝对目录和 SKILL.md 路径的提示词">${ico('copy',16)}复制提示词</button>
       <span class="push"></span>${action('open','folder-open','打开目录')}${action('remove','trash-2','删除技能','danger')}`}
    </div>
  </article>`;
}
function empty(filtered){
  const [icon,title,hint]=filtered?['search','没有匹配的技能','试试其他名称，或清除当前筛选条件。']:
    page==='star'?['star','还没有收藏','点击技能卡片右上角的星标，即可在这里快速找到它。']:
    page==='trash'?['trash-2','回收站是空的','从这里可以将已删除的技能恢复到原来的位置。']:
    ['folder-search','没有找到技能','请添加含有 SKILL.md 的文件夹，或重新扫描。'];
  return `<div class="empty">${ico(icon,38)}<h3>${title}</h3><p>${hint}</p>${filtered?'<button class="button" data-op="reset">清除筛选</button>':''}</div>`;
}
const btn=(op,label,icon='',style='')=>`<button class="button ${style}" data-op="${op}">${icon?ico(icon,16):''}${label}</button>`;
const closeBtn=btn('close','取消');
function show(title,content,footer,style='',item=null){
  modal=item;
  $('#toast').hidden=true;
  dialog.className=style;
  dialog.innerHTML=`<div class="dialog-head"><h2 id="dialogTitle">${title}</h2>${action('close','x','关闭')}</div>
    <div class="dialog-body">${content}</div><div id="modal-error" role="alert"></div>
    <div class="dialog-foot">${footer}</div>`;
  if(!dialog.open)dialog.showModal();
  if($('#folderInput'))$('#folderInput').focus();
  if($('#ack')){
    const ack=$('#ack'), confirm=$('[data-op="confirm"]');
    confirm.disabled=true;
    ack.onchange=()=>confirm.disabled=!ack.checked;
  }
}
function detail(s){
  const trash=!!s.id;
  const aliases=s.aliases?.length?`<h4>共享入口</h4>${s.aliases.map(a=>`<code>${escape(a)}</code>`).join('')}`:'';
  show('技能详情',`<div class="hero">${avatar(s)}<div><h3>${escape(s.name)}</h3>
    <div class="meta">${escape(s.source)}<b>·</b>${escape(s.origin)}<b>·</b>${trash?'删除于 ':'更新于 '}${escape(s.edited||s.date)}</div></div></div>
    <h4>技能用途</h4><p>${escape(s.summary)}</p>
    ${s.summary!==s.description?`<details><summary>查看原始说明</summary><p>${escape(s.description)}</p></details>`:''}
    <h4>${trash?'原始目录':'技能目录'}</h4>
    <div class="path-row"><code>${escape(s.path)}</code>${trash?'':action('path','copy','复制目录')+action('open','folder-open','打开目录')}</div>
    ${aliases}
    ${trash?'<h4>回收内容</h4><p>'+({file:'入口文件 SKILL.md',folder:'技能目录及已关联的链接',link:'目录链接'})[s.mode]+'</p>':
      `<h4>Agent 提示词</h4><pre>${escape(s.prompt)}</pre>`}`,
    trash?closeBtn+btn('restore','恢复技能','archive-restore','primary'):
      btn('remove','删除技能','trash-2','text-red')+'<span class="push"></span>'+btn('copy','复制提示词','copy','primary'),'details',s);
}
function removeDialog(s){
  const ack=s.aliases.length||s.mode!=='folder';
  const notes={
    folder:'整个技能文件夹及其中的文件将移入 SkillShelf 回收站，可从回收站恢复。',
    link:'只移走指向该技能的目录链接，原始文件保持不变。',
    file:'只将入口文件 SKILL.md 移入回收站，其余项目文件和资源保持不变。'
  };
  const protectedSkill=['plugin','system'].includes(s.kind);
  show('删除技能',`<p>确认删除 <strong>${escape(s.name)}</strong> 吗？</p>
    <code>${escape(s.path+(s.mode==='file'?'\\SKILL.md':''))}</code>
    <p>${notes[s.mode]}</p>
    ${s.aliases.length?`<h4>以下共享入口也会受影响</h4>${s.aliases.map(a=>`<code>${escape(a)}</code>`).join('')}`:''}
    ${protectedSkill?`<div class="caution">${ico('triangle-alert',18)}<span>该技能由${s.kind==='plugin'?'插件':'系统'}管理。删除可能影响相关功能，更新时也可能重新安装。</span></div>`:''}
    ${ack?'<label class="ack"><input type="checkbox" id="ack">我已核对路径并了解影响范围</label>':''}`,
    closeBtn+btn('confirm','移入回收站','trash-2','remove-btn'),'remove-dialog',s);
}
function addDialog(){
  show('添加扫描目录',`<p>选择一个技能文件夹、技能集合或项目根目录。新发现的技能会显示在「项目技能」中。</p>
    <div class="folder-text"><input id="folderInput" placeholder="粘贴本地文件夹的完整路径" autocomplete="off" aria-label="文件夹路径">${btn('choose','浏览','folder-open')}</div>
    <p class="soft">只扫描入口文件及常见的 skills 子目录，不复制文件。</p>`,
    closeBtn+btn('submit-folder','添加并扫描','plus','primary'));
}
function settings(){
  show('扫描目录',`<p class="soft">启动时自动刷新。移除手动添加的目录仅停止扫描，不会删除文件。</p>
      ${data.warnings.length?`<div class="issues">${data.warnings.map(w=>`<p>${escape(w)}</p>`).join('')}</div>`:''}
      <div class="root-list">${data.roots.map((r,i)=>`<div class="root" data-root="${i}">
        <div><strong>${escape(r.source)} <span>${r.custom?'手动添加':kindLabel[r.kind]} · ${r.count} 个入口</span></strong><code>${escape(r.path)}</code></div>
        ${action('root-open','folder-open','打开目录')}${r.custom?action('forget','x','停止扫描这个目录','danger'):''}</div>`).join('')||'<p>还没有发现扫描目录。</p>'}</div>`,
      btn('close','完成')+btn('add','添加目录','plus','primary'),'settings');
}
function stats(){
  const unique=new Set(list.map(s=>s.name.toLowerCase())).size;
  const shared=Number($('#count').dataset.shared);
  show('统计方式',`<p>当前列表有 <strong>${list.length}</strong> 个独立技能目录，合计 <strong>${unique}</strong> 个不同名称。${shared?'已合并 '+shared+' 个指向相同目录的共享入口。':''}</p>
    <p>同名技能的不同安装位置和版本可分别使用。共享目录按主路径归类，在详情中可查看其他入口。</p>
    <p>「已安装技能」统计本机用户目录、系统内置以及插件缓存中的技能文件，并不表示当前 Agent 已启用全部技能。「项目技能」单独统计。</p>`,
    btn('settings','查看扫描目录','folder-cog')+btn('close','知道了','','primary'));
}
function sortMenu(open){
  const m=$('#sortMenu');
  if(open) m.innerHTML=sorts.map(([k,l,i])=>`<button role="menuitem" data-sort="${k}" class="${order===k?'chosen':''}">${ico(i,16)}${l}${order===k?ico('check',16):''}</button>`).join('');
  m.hidden=!open;
  $('#order').setAttribute('aria-expanded',open);
}
function clearSearch(){search.value=''; tab='all';}
async function scan(silent=false){
  if(busy)return;
  busy=true;
  $('#scan').disabled=true;
  try{
    const result=await call('scan');
    apply(result);
    if(!silent)notify(result.warnings.length?'扫描完成，部分目录有提示':'扫描完成',result.warnings.length?'error':'ok');
  }catch(e){notify(e.message,'error');$('#status').textContent='扫描失败，请重试';}
  finally{busy=false;$('#scan').disabled=false}
}
async function run(op,s,b){
  switch(op){
    case 'scan':return scan();
    case 'clear':search.value='';render(true);search.focus();return;
    case 'reset':clearSearch();render(true);return;
    case 'grid':case 'list':
      data.prefs.view=await call('view',op);render(true);return;
    case 'sort':return sortMenu($('#sortMenu').hidden);
    case 'detail':return detail(s);
    case 'remove':return removeDialog(s);
    case 'close':dialog.close();return;
    case 'add':return addDialog();
    case 'stats':return stats();
    case 'settings':return settings();
    case 'favorite':
      data.prefs.stars=await call('favorite',s.path);
      render();
      notify(favorite(s)?'已添加到我的收藏':'已取消收藏');
      return;
    case 'path':case 'copy':
      await call(op,s.path);
      if(dialog.open){
        const original=b.dataset.initial||b.innerHTML; b.dataset.initial=original;
        b.innerHTML=ico('check',16)+(op==='copy'?'已复制':'');
        setTimeout(()=>b.innerHTML=original,1500);
      }else{
        notify('已复制提示词，包含技能目录和 SKILL.md 路径');
      }
      return;
    case 'open':return call('open',s.path);
    case 'confirm':{
      const result=await call('remove',s.path,$('#ack')?.checked||false);
      dialog.close(); apply(result.library);
      notify('已移入回收站','ok',result.ticket);return;
    }
    case 'restore':case 'undo':{
      const result=await call('restore',op==='undo'?b.dataset.id:s.id);
      if(dialog.open)dialog.close();
      apply(result);notify('技能已恢复到原位置');return;
    }
    case 'choose':{
      const folder=await call('choose');
      if(folder&&$('#folderInput'))$('#folderInput').value=folder;return;
    }
    case 'submit-folder':{
      const result=await call('add',$('#folderInput').value);
      dialog.close();page='project';clearSearch();apply(result);render(true);
      const count=result.roots.find(r=>r.path===result.prefs.folders.at(-1))?.count||0;
      notify(count?'此目录中发现 '+count+' 个技能入口':'已添加目录，暂未找到 SKILL.md');return;
    }
    case 'root-open':case 'forget':{
      const root=data.roots[Number(b.closest('[data-root]').dataset.root)];
      if(op==='root-open')return call('open',root.path);
      apply(await call('forget',root.path));settings();return;
    }
  }
}
document.addEventListener('click',async e=>{
  const el=e.target.closest('button');
  if(!e.target.closest('.sortbox'))sortMenu(false);
  if(e.target===dialog){
    const r=dialog.getBoundingClientRect();
    if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)dialog.close();
    return;
  }
  if(busy||el?.disabled)return;
  if(!data){if(el?.dataset.op==='scan')await scan();return;}
  if(el?.dataset.page){
    page=el.dataset.page;clearSearch();render(true);return;
  }
  if(el?.dataset.tab){
    tab=el.dataset.tab;render(true);return;
  }
  if(el?.dataset.sort){
    order=el.dataset.sort; sortMenu(false);render(true);return;
  }
  if(e.target.closest('#status')&&data.warnings.length)return settings();
  const card=e.target.closest('article');
  const op=el?.dataset.op||(card?'detail':null);
  if(!op)return;
  const selected=card?list[Number(card.dataset.i)]:modal;
  if($('#modal-error'))$('#modal-error').textContent='';
  if(op==='scan')return scan();
  busy=true;
  try{await run(op,selected,el)}
  catch(err){ notify(err.message,'error'); }
  finally{busy=false;}
});
search.addEventListener('input',()=>{if(data)render(true)});
dialog.addEventListener('close',()=>{modal=null});
document.addEventListener('keydown',e=>{
  if(dialog.open){
    if(e.key==='Enter' && e.target.id==='folderInput'&&!e.isComposing) $('[data-op="submit-folder"]').click();
    return;
  }
  if(e.key==='Escape'){
    if(!$('#sortMenu').hidden)sortMenu(false);
    else if(search.value) {search.value='';render(true)}
  }
  if(e.key==='F5'){e.preventDefault();scan()}
  if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();search.focus();search.select()}
});
scan(true);
