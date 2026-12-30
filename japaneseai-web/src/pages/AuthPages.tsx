import ActionButton, { ActionLink } from '../components/ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { MeaningLanguageSelect } from '../components/MeaningLanguage'
import { useEffect, useRef, useState } from 'react'
import LoadingSpinner from '../components/LoadingSpinner'
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { authProviders, authRequest, googleLoginUrl, login } from '../api/authApi'
import { useAuth } from '../components/AuthContext'
import './AuthPages.css'

// eslint-disable-next-line react-refresh/only-export-components -- Pure redirect helper tested independently.
export function safeReturnUrl(value:string|null,fallback='/dashboard'){return value?.startsWith('/')&&!value.startsWith('//')&&!value.includes('\\')&&!Array.from(value).some(c=>c.charCodeAt(0)<32)?value:fallback}
const titles:Record<string,string>={login:'Chào mừng bạn trở lại',signup:'Bắt đầu học cùng OhlaJapa','check-email':'Kiểm tra hộp thư của bạn','confirm-email':'Xác nhận email','forgot-password':'Quên mật khẩu?','reset-password':'Tạo mật khẩu mới'}
const externalErrorMessages:Record<string,string>={
  google_cancelled:'Bạn đã hủy đăng nhập bằng Google.',
  google_disabled:'Tài khoản của bạn đang bị khóa hoặc tạm ngừng hoạt động.',
  google_unavailable:'Đăng nhập bằng Google hiện chưa được bật trên hệ thống.',
  google_failed:'Chưa thể đăng nhập bằng Google. Hãy thử lại.',
}
export default function AuthPages(){
  useUiLanguage();
const location=useLocation();return <AuthForm key={location.pathname+location.search} page={location.pathname.slice(1)}/>}
function AuthForm({page}:{page:string}){
  const language=useUiLanguage();

  const [params]=useSearchParams();const navigate=useNavigate();const {user,setUser}=useAuth()
  const [email,setEmail]=useState(params.get('email')??'');const [name,setName]=useState('');const [password,setPassword]=useState('');const [confirm,setConfirm]=useState('');const [remember,setRemember]=useState(false);const [show,setShow]=useState(false)
  const [confirmTouched,setConfirmTouched]=useState(false)
  const mismatch=(page==='signup'||page==='reset-password')&&confirmTouched&&password!==confirm
  const authErrorCode=params.get('authError')
  const initialError=page==='confirm-email'&&(!email||!params.get('token'))
    ?(language==='en'?'This link is invalid or expired. Request a new email.':'Link không hợp lệ hoặc đã hết hạn. Hãy yêu cầu email mới.')
    :(authErrorCode?(externalErrorMessages[authErrorCode]??externalErrorMessages.google_failed):'')
  const [busy,setBusy]=useState(page==='confirm-email'&&!!email&&!!params.get('token'));const [error,setError]=useState(initialError);const [message,setMessage]=useState('')
  const [googleEnabled,setGoogleEnabled]=useState(false)
  const confirmation=useRef<Promise<unknown>|null>(null)
  const [confirmationRetry,setConfirmationRetry]=useState(0)
  useEffect(()=>{
    if(!authErrorCode)return
    const next=new URLSearchParams(params)
    next.delete('authError')
    const qs=next.toString()
    window.history.replaceState(null,'',window.location.pathname+(qs?'?'+qs:''))
  },[authErrorCode,params])
  useEffect(()=>{
    if(page!=='login'&&page!=='signup')return
    let active=true
    void authProviders().then(p=>{if(active)setGoogleEnabled(Boolean(p?.google))}).catch(()=>{})
    return()=>{active=false}
  },[page])
  useEffect(()=>{
    if(page!=='confirm-email')return
    let active=true
    const token=params.get('token')??''
    if(!email||!token)return
    // Keep the accepted request alive on navigation. StrictMode shares the same promise.
    confirmation.current??=authRequest('confirm-email',{email,token})
    void confirmation.current.then(()=>{if(active)navigate('/email-confirmed',{replace:true})}).catch(e=>{if(active){setError((e as Error).message);setBusy(false)}})
    return()=>{active=false}
  },[page,email,params,navigate,confirmationRetry])
  if(user&&(page==='login'||page==='signup'))return <Navigate to={safeReturnUrl(params.get('returnUrl'),user.roles.includes('Admin')?'/admin':'/dashboard')} replace/>
  async function submit(event:React.FormEvent){
    event.preventDefault();if(busy)return;setError('');setMessage('')
    if((page==='signup'||page==='reset-password')&&password!==confirm){setConfirmTouched(true);document.getElementById('auth-confirm-password')?.focus();return}
    setBusy(true)
    try{
      if(page==='login'){const account=await login(email,password,remember);setUser(account);navigate(safeReturnUrl(params.get('returnUrl'),account.roles.includes('Admin')?'/admin':'/dashboard'),{replace:true});return}
      if(page==='signup'){await authRequest('register',{email,password,displayName:name,language});navigate('/check-email?email='+encodeURIComponent(email));return}
      const route=page==='check-email'?'resend-confirmation':page
      const result=await authRequest<{message:string}>(route,{email,language,...(page==='confirm-email'||page==='reset-password'?{token:params.get('token')??''}:{}),...(page==='reset-password'?{password}:{})})
      setMessage(result.message)
      if(page==='confirm-email'||page==='reset-password')window.history.replaceState(null,'',window.location.pathname)
    }catch(e){setError(e instanceof Error?e.message:t('Có lỗi xảy ra. Hãy thử lại.'))}finally{setBusy(false)}
  }
  const passwordPage=['login','signup','reset-password'].includes(page)
  return <div className="auth-page"><a className="skip-link" href="#main-content">{t("Đến nội dung chính")}</a><header className="auth-header"><Link to="/login" className="auth-brand"><span lang="ja">あ</span> OhlaJapa</Link><MeaningLanguageSelect /></header><main id="main-content" tabIndex={-1} className="auth-layout"><aside className="auth-welcome"><div className="auth-japan-scene" aria-hidden="true"><span className="auth-sun"/><span className="auth-mountain"/><span className="auth-japan-caption" lang="ja">学びの旅</span></div><span className="auth-eyebrow">{t("一歩ずつ · Mỗi ngày một bước tiến")}</span><p className="auth-lead">{t("Thêm một từ mới.")}<br/>{t("Gần hơn với tiếng Nhật.")}</p><p>{t("Tra cứu, đọc, ghi nhớ — lưu hành trình học theo cách của bạn.")}</p><img src="/study-neko.svg" width="270" height="202" alt=""/></aside><section className="auth-card" aria-labelledby="auth-title"><span className="auth-eyebrow">ようこそ · OhlaJapa</span><h1 id="auth-title">{page==='email-confirmed'?(language==='en'?'You’re ready to learn!':'Sẵn sàng học cùng OhlaJapa!'):t(titles[page]??titles.login)}</h1>
    {page==='check-email'&&<p>{t("Hãy mở email xác nhận để hoàn tất đăng ký. Chưa nhận được? Bạn có thể gửi lại bên dưới.")}</p>}
    {page==='confirm-email'&&<div className="auth-confirmation" aria-busy={busy}>
      {busy&&<LoadingSpinner variant="section" label={language==='en'?'Confirming your email…':'Đang xác nhận email của bạn…'}/>}
      {error&&<><p role="alert" className="auth-error">{t(error)}</p><div className="auth-confirm-actions">{email&&params.get('token')&&<ActionButton icon="retry" onClick={()=>{confirmation.current=null;setBusy(true);setError('');setConfirmationRetry(x=>x+1)}}>{t('Thử lại')}</ActionButton>}<ActionLink icon="mail" to="/check-email">{t('Gửi lại email xác nhận')}</ActionLink></div></>}
    </div>}
    {page==='email-confirmed'&&<div className="auth-confirmation"><img src="/study-neko.svg" width="160" height="120" alt="OhlaNeko"/><p role="status">{language==='en'?'Your email is confirmed. Sign in to start your learning journey.':'Email đã được xác nhận. Đăng nhập để bắt đầu hành trình học nhé!'}</p><ActionLink icon="login" variant="primary" to="/login">{t('Đăng nhập')}</ActionLink></div>}
    {page==='forgot-password'&&<p>{t("Nhập email đã đăng ký để nhận hướng dẫn đặt lại mật khẩu.")}</p>}
    {page!=='confirm-email'&&page!=='email-confirmed'&&<form onSubmit={event=>void submit(event)}><fieldset aria-busy={busy} disabled={busy||((page==='confirm-email'||page==='reset-password')&&!!message)}>
      {page==='signup'&&<label>{t("Tên hiển thị")}<input value={name} onChange={e=>setName(e.target.value)} required maxLength={80} autoComplete="nickname"/></label>}
      <label>Email<input type="email" value={email} onChange={e=>setEmail(e.target.value)} required maxLength={254} autoComplete="email" readOnly={page==='confirm-email'||page==='reset-password'}/></label>
      {passwordPage&&<><label>{t("Mật khẩu")}<div className="auth-password"><input type={show?'text':'password'} value={password} onChange={e=>setPassword(e.target.value)} required minLength={8} maxLength={128} autoComplete={page==='login'?'current-password':'new-password'} aria-describedby={page==='login'?undefined:'password-rules'}/><ActionButton icon={show?'eyeOff':'eye'} type="button" onClick={()=>setShow(x=>!x)} aria-label={show?t('Ẩn mật khẩu'):t('Hiện mật khẩu')}>{show?t('Ẩn'):t('Hiện')}</ActionButton></div></label>{page!=='login'&&<><p className="auth-hint" id="password-rules">{t("Tối thiểu 8 ký tự.")}</p><label>{t("Nhập lại mật khẩu")}<input id="auth-confirm-password" onBlur={()=>setConfirmTouched(true)} type={show?'text':'password'} value={confirm} onChange={e=>setConfirm(e.target.value)} required minLength={8} maxLength={128} autoComplete="new-password" aria-invalid={mismatch || undefined} aria-describedby={mismatch?"password-match-error":undefined}/></label>{mismatch&&<p id="password-match-error" className="auth-error" role="alert">{t("Hai mật khẩu chưa khớp.")}</p>}</>}</>}
      {page==='login'&&<div className="auth-options"><label><input type="checkbox" checked={remember} onChange={e=>setRemember(e.target.checked)}/>{t("Ghi nhớ đăng nhập")}</label><ActionLink icon="mail" to="/forgot-password">{t("Quên mật khẩu?")}</ActionLink></div>}
      {error&&<p role="alert" className="auth-error">{t(error)}</p>}{message&&<p role="status" className="auth-message">{t(message)}</p>}
      <ActionButton icon={page==='login'?'login':page==='signup'?'userPlus':page==='reset-password'?'save':page==='confirm-email'?'check':'mail'} pending={busy} type="submit" className="auth-submit btn btn--primary">{busy?t('Đang xử lý…'):page==='login'?t('Đăng nhập'):page==='signup'?t('Tạo tài khoản'):page==='check-email'?t('Gửi lại email xác nhận'):page==='confirm-email'?t('Xác nhận email'):page==='reset-password'?t('Lưu mật khẩu mới'):t('Gửi hướng dẫn')}</ActionButton>
    </fieldset></form>}
    {(page==='login'||page==='signup')&&googleEnabled&&<>
      <div className="auth-divider" role="separator"><span>{t('hoặc')}</span></div>
      <a className="auth-google-button" href={googleLoginUrl(safeReturnUrl(params.get('returnUrl'),''),remember)} aria-disabled={busy||undefined} onClick={event=>{if(busy){event.preventDefault();return}setBusy(true)}}>
        <svg aria-hidden="true" className="auth-google-icon" width="18" height="18" viewBox="0 0 24 24">
          <path fill="#4285F4" d="M23.49 12.27c0-.79-.07-1.54-.2-2.27H12v4.3h6.44a5.5 5.5 0 0 1-2.39 3.61v3h3.87c2.26-2.08 3.57-5.15 3.57-8.64Z"/>
          <path fill="#34A853" d="M12 24c3.24 0 5.95-1.07 7.93-2.91l-3.87-3c-1.07.72-2.45 1.15-4.06 1.15-3.12 0-5.77-2.11-6.71-4.95H1.29v3.1A12 12 0 0 0 12 24Z"/>
          <path fill="#FBBC05" d="M5.29 14.29A7.2 7.2 0 0 1 4.91 12c0-.79.14-1.56.38-2.29v-3.1H1.29A12 12 0 0 0 0 12c0 1.94.46 3.77 1.29 5.39l4-3.1Z"/>
          <path fill="#EA4335" d="M12 4.75c1.76 0 3.34.61 4.59 1.8l3.44-3.44C17.95 1.19 15.24 0 12 0A12 12 0 0 0 1.29 6.61l4 3.1c.94-2.84 3.59-4.96 6.71-4.96Z"/>
        </svg>
        <span>{t('Tiếp tục với Google')}</span>
      </a>
    </>}
    {page!=='email-confirmed'&&(page==='signup'?<p className="auth-switch">{t("Đã có tài khoản?")} <ActionLink icon="login" to="/login">{t("Đăng nhập")}</ActionLink></p>:<p className="auth-switch">{page==='login'?<>{t("Chưa có tài khoản?")} <ActionLink icon="userPlus" to="/signup">{t("Đăng ký")}</ActionLink></>:<ActionLink icon="login" to="/login">{t("Quay lại đăng nhập")}</ActionLink>}</p>)}
    {page==='login'&&<ActionLink icon="mail" className="auth-resend" to="/check-email">{t("Gửi lại email xác nhận")}</ActionLink>}
    </section></main><footer className="auth-footer">© {new Date().getFullYear()} {t("OhlaJapa · Học tiếng Nhật mỗi ngày")}</footer></div>
}
