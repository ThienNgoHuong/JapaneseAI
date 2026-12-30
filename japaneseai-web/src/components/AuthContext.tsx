import ActionButton from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { currentUser, logout, resetCsrf, type AuthUser } from '../api/authApi'
import LoadingSpinner from './LoadingSpinner'

type AuthState={user:AuthUser|null;loading:boolean;error:string;setUser:(user:AuthUser|null)=>void;signOut:()=>Promise<void>;retry:()=>void}
const Auth=createContext<AuthState|null>(null)
// eslint-disable-next-line react-refresh/only-export-components -- Shared auth context hook.
export function useAuth(){const value=useContext(Auth);if(!value)throw new Error('Missing AuthProvider');return value}
export function AuthProvider({children}:{children:ReactNode}){
  useUiLanguage();

  const [user,setUser]=useState<AuthUser|null>(null);const [loading,setLoading]=useState(true);const [error,setError]=useState('');const [revision,setRevision]=useState(0)
  const epoch=useRef(0)
  const updateUser=useCallback((value:AuthUser|null)=>{epoch.current++;setUser(value);setLoading(false);setError('')},[])
  useEffect(()=>{let active=true;const version=epoch.current;void currentUser().then(value=>{if(active&&version===epoch.current){setUser(value);setLoading(false);setError('')}}).catch(()=>{if(active&&version===epoch.current){setError(t('Không tải được phiên đăng nhập. Hãy kiểm tra API rồi thử lại.'));setLoading(false)}});return()=>{active=false}},[revision])
  const expire=useCallback(()=>{updateUser(null);resetCsrf();window.dispatchEvent(new Event('flashcards-session-ended'))},[updateUser])
  useEffect(()=>{window.addEventListener('auth-expired',expire);return()=>window.removeEventListener('auth-expired',expire)},[expire])
  async function signOut(){await logout();expire();window.location.replace('/login')}
  function retry(){setLoading(true);setRevision(x=>x+1)}
  return <Auth.Provider value={{user,loading,error,setUser:updateUser,signOut,retry}}>{children}</Auth.Provider>
}
export function RequireAuth(){
  useUiLanguage();

  const {user,loading,error,retry}=useAuth();const location=useLocation()
  if(loading)return <main className="auth-status"><LoadingSpinner variant="page" label={t("Đang kiểm tra đăng nhập…")}/></main>
  if(error)return <main className="auth-status"><p role="alert">{t(error)}</p><ActionButton icon="retry" onClick={retry}>{t("Thử lại")}</ActionButton></main>
  if(!user)return <Navigate to={`/login?returnUrl=${encodeURIComponent(location.pathname+location.search)}`} replace/>
  return <Outlet/>
}
export function RequireAdmin(){
  useUiLanguage();
const {user}=useAuth();return user?.roles.includes('Admin')?<Outlet/>:<main id="main-content" className="container"><h1>{t("Bạn không có quyền truy cập trang này.")}</h1></main>}
