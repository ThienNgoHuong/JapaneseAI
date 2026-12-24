import { resolveApiUrl } from './apiConfig'
import { translate as t } from '../i18n/language'
export interface AuthUser { id:string;email:string;displayName:string;roles:string[] }
let csrf:Promise<string>|undefined
export function resetCsrf(){csrf=undefined}
async function csrfToken(){
  csrf??=fetch(resolveApiUrl('/api/auth/csrf'),{credentials:'same-origin',cache:'no-store'}).then(async response=>{
    if(!response.ok)throw new Error(t('Không tạo được phiên bảo mật. Hãy tải lại trang.'))
    return (await response.json() as {token:string}).token
  }).catch(error=>{csrf=undefined;throw error})
  return csrf
}
export async function secureFetch(url:string,options:RequestInit={}){
  const headers=new Headers(options.headers)
  if(!['GET','HEAD','OPTIONS'].includes((options.method??'GET').toUpperCase()))headers.set('X-CSRF-TOKEN',await csrfToken())
  const response=await fetch(resolveApiUrl(url),{...options,headers,credentials:'same-origin'})
  if(response.status===401&&!url.startsWith('/api/auth/'))window.dispatchEvent(new Event('auth-expired'))
  return response
}
export async function authRequest<T>(route:string,body?:unknown):Promise<T>{
  const response=await secureFetch('/api/auth/'+route,{method:body===undefined?'GET':'POST',cache:'no-store',headers:body===undefined?{}:{'Content-Type':'application/json'},body:body===undefined?undefined:JSON.stringify(body)})
  if(!response.ok){const data=await response.json().catch(()=>null);throw new Error(response.status===429?t('Bạn thao tác quá nhanh. Hãy chờ một phút rồi thử lại.'):data?.message??(response.status===400?t('Thông tin chưa hợp lệ. Hãy kiểm tra các trường đã nhập.'):t('Không thực hiện được yêu cầu. Hãy thử lại.')))}
  return response.status===204?undefined as T:response.json()
}
export async function currentUser():Promise<AuthUser|null>{const response=await fetch(resolveApiUrl('/api/auth/me'),{credentials:'same-origin',cache:'no-store'});if(response.status===401)return null;if(!response.ok)throw new Error(t('Không tải được phiên đăng nhập.'));return response.json()}
export async function login(email:string,password:string,rememberMe:boolean){const user=await authRequest<AuthUser>('login',{email,password,rememberMe});resetCsrf();return user}
export async function logout(){const response=await secureFetch('/api/auth/logout',{method:'POST'});if(!response.ok&&response.status!==401)throw new Error(t('Chưa đăng xuất được. Hãy thử lại.'));resetCsrf()}
