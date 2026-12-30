'use strict'
// Small local illustrations when the player has no Steam cover. No image fetch or disk cache.
const coverPalettes=[
 ['#23204b','#9472ba','#ffb790','#fff1bd','#945a91','#473d75','#201e41'],
 ['#174a62','#60b9b1','#ffe6a1','#fff5c4','#5d9e8e','#26726b','#153745'],
 ['#36283c','#b95959','#ffb66b','#fff0b6','#a75044','#612e3d','#2b2339'],
 ['#102b59','#526ca8','#f19eb1','#ffe6de','#6f6895','#3e497d','#151d41'],
 ['#1e3440','#427f9c','#afe1e0','#d8ffff','#5192a8','#2b6486','#132c47'],
 ['#301f54','#974688','#fb9baa','#ffd3b4','#8d4182','#4d2c6f','#211635']
]
const coverTheme=g=>({'2054970':0,'413150':1,'2272360':2,'1091500':5}[g?.id]??
 [...String(g?.id)].reduce((n,c)=>(n*31+c.charCodeAt(0))%coverPalettes.length,0))
const landscape=[
 `<path fill="var(--far)" d="M0 137L58 81 78 98 113 68 180 123 209 105 260 145 318 88 353 117 389 84 440 120 510 81V204H0Z"/>
 <path fill="var(--mid)" d="M0 148L40 120 66 146 91 131 130 155 196 174 255 145 280 151 317 108 340 135 375 147 439 85 510 132V204H0Z"/>
 <path fill="var(--near)" d="M0 123L85 158 92 170 146 167 205 205H0ZM260 204L303 181 317 176 325 164 369 156 383 120 401 127 410 118 438 108 464 127 493 114 510 119V204Z"/>
 <path fill="var(--near)" d="M371 142V97H368L375 80 381 97H379V109H388V75H385L392 52 400 75H397V98H406V88H403L411 68 418 88H415V126ZM392 56V42L411 46 392 50Z"/>
 <path stroke="var(--sun)" stroke-width="2" d="M392 79v7m17 10v4m-34 8v5"/>`,
 `<path fill="var(--far)" d="M0 110Q88 52 161 120T322 119Q400 71 504 120V208H0Z"/>
 <path fill="var(--mid)" d="M0 155Q96 120 208 150T360 140Q413 98 510 136V207H0Z"/>
 <path fill="var(--near)" d="M0 206V171Q60 140 201 185L296 206ZM115 206Q244 167 330 170Q436 149 510 137V206Z"/>
 <g transform="translate(378 104)" fill="var(--near)"><path d="M-13 65L-9 5 -16 5 0 -11 16 5 10 5 15 65Z"/><g transform="rotate(18)" stroke="var(--near)" stroke-width="2"><path d="M-46 0H46M0 -46V46"/><path d="M0 -19H-7V-46H0ZM0 19H7V46H0ZM19 0V-7H46V0ZM-19 0V7H-46V0Z"/></g><path stroke="var(--sun)" stroke-width="3" d="M2 32v6"/></g>
 <path fill="var(--near)" d="M62 175V128Q30 130 48 94Q65 58 81 104T68 136V175ZM116 183V144Q99 146 108 125T128 127Q135 147 121 144V183Z"/>`,
 `<path fill="var(--far)" d="M0 148V91H25V116H41V76H67V141H130V110H167V86H179V123H229V112H258V140H304V81H317V108H368V92H385V139H422V42H433V70H457V127H510V205H0Z"/>
 <path fill="var(--mid)" d="M0 206V120H112V152H161V117H182V170H220V154H244V126H265V168H335V111H376V162H423V87H453V107H481V76H510V206Z"/>
 <path fill="var(--near)" d="M0 207V63H27V98H58V146H94V83H119V146H137V122H156V176H212V201H265V183H284V163H331V111H360V89H384V44H391V83H403V157H430V121H450V140H487V94H510V207Z"/>
 <path stroke="var(--near)" stroke-width="2" d="M389 66V18M108 135V44M31 115V77M153 173V92"/>
 <path stroke="var(--sun)" stroke-width="3" stroke-dasharray="5 6" opacity=".75" d="M100 99v30m8-30v15m240 13v26m29-53v44m11-44v18m50 15v18m-49-131v4M25 143h28m5 17h75m185 20h29"/>`
]
function gameArtwork(g,art){
 const theme=coverTheme(g),[a,b,c,sun,far,mid,near]=coverPalettes[theme]
 const sky=`--skyA:${a};--skyB:${b};--skyC:${c};--sun:${sun};--far:${far};--mid:${mid};--near:${near}`
 if(art==='icon')return `<div class="icon painted" style="${sky}">${icon('Gamepad2',17)}</div>`
 const x=[316,291,321,265,315,315][theme]
 return `<div class="${art} painted" style="${sky}"><svg viewBox="0 0 500 202" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
 <circle cx="${x}" cy="75" r="62" fill="${sun}" opacity=".09"/><circle cx="${x}" cy="75" r="49" fill="${sun}" opacity=".14"/><circle cx="${x}" cy="75" r="39" fill="${sun}"/>
 <path stroke="#fff" opacity=".48" stroke-linecap="round" stroke-width="2" d="M60 61H144M79 54H100M241 97H337M200 88H255M424 61H465"/>
 <path stroke="${sun}" stroke-width="3" opacity=".8" stroke-linecap="round" d="M69 27h.3m-12 13h.2m160 9h.3m-45-31h.3m180 12h.4m76 9h.4"/>
 ${landscape[theme%3]}</svg></div>`
}
