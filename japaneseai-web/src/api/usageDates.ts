export function usageDateRange(preset:string,now=new Date()){
 const day=new Date(now.getTime()+7*3600000).toISOString().slice(0,10)
 if(preset==='today')return {from:day,to:day}
 if(preset==='month')return {from:day.slice(0,7)+'-01',to:day}
 return {from:new Date(Date.parse(day+'T00:00:00Z')-6*86400000).toISOString().slice(0,10),to:day}
}
