import { useState } from 'react'
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { authRequest, login } from '../api/authApi'
import { useAuth } from '../components/AuthContext'
import './AuthPages.css'

// eslint-disable-next-line react-refresh/only-export-components -- Pure redirect helper tested independently.
export function safeReturnUrl(value:string|null){return value?.startsWith('/')&&!value.startsWith('//')&&!value.includes('\\')&&!Array.from(value).some(c=>c.charCodeAt(0)<32)?value:'/dictionary'}
const titles:Record<string,string>={login:'Chào mừng bạn trở lại',signup:'Bắt đầu học cùng OhlaJapa','check-email':'Kiểm tra hộp thư của bạn','confirm-email':'Xác nhận email','forgot-password':'Quên mật khẩu?','reset-password':'Tạo mật khẩu mới'}
export default function AuthPages(){const location=useLocation();return <AuthForm key={location.pathname+location.search} page={location.pathname.slice(1)}/>}
function AuthForm({page}:{page:string}){
  const [params]=useSearchParams();const navigate=useNavigate();const {user,setUser}=useAuth()
  const [email,setEmail]=useState(params.get('email')??'');const [name,setName]=useState('');const [password,setPassword]=useState('');const [confirm,setConfirm]=useState('');const [remember,setRemember]=useState(false);const [show,setShow]=useState(false)
  const [busy,setBusy]=useState(false);const [error,setError]=useState('');const [message,setMessage]=useState('')
  if(user&&(page==='login'||page==='signup'))return <Navigate to={safeReturnUrl(params.get('returnUrl'))} replace/>
  async function submit(event:React.FormEvent){
    event.preventDefault();if(busy)return;setError('');setMessage('')
    if((page==='signup'||page==='reset-password')&&password!==confirm){setError('Hai mật khẩu chưa khớp.');return}
    setBusy(true)
    try{
      if(page==='login'){const account=await login(email,password,remember);setUser(account);navigate(safeReturnUrl(params.get('returnUrl')),{replace:true});return}
      if(page==='signup'){await authRequest('register',{email,password,displayName:name});navigate('/check-email?email='+encodeURIComponent(email));return}
      const route=page==='check-email'?'resend-confirmation':page
      const result=await authRequest<{message:string}>(route,{email,...(page==='confirm-email'||page==='reset-password'?{token:params.get('token')??''}:{}),...(page==='reset-password'?{password}:{})})
      setMessage(result.message)
      if(page==='confirm-email'||page==='reset-password')window.history.replaceState(null,'',window.location.pathname)
    }catch(e){setError(e instanceof Error?e.message:'Có lỗi xảy ra. Hãy thử lại.')}finally{setBusy(false)}
  }
  const passwordPage=['login','signup','reset-password'].includes(page)
  return <main className="auth-page"><Link to="/login" className="auth-brand"><span lang="ja">あ</span> OhlaJapa</Link><div className="auth-layout"><aside className="auth-welcome"><span className="auth-eyebrow">一歩ずつ · Mỗi ngày một bước tiến</span><h1>Thêm một từ mới.<br/>Gần hơn với tiếng Nhật.</h1><p>Tra cứu, đọc, ghi nhớ — lưu hành trình học theo cách của bạn.</p><img src="/study-neko.svg" width="270" height="202" alt=""/></aside><section className="auth-card" aria-labelledby="auth-title"><span className="auth-eyebrow">ようこそ · OhlaJapa</span><h2 id="auth-title">{titles[page]??titles.login}</h2>
    {page==='check-email'&&<p>Hãy mở email xác nhận để hoàn tất đăng ký. Chưa nhận được? Bạn có thể gửi lại bên dưới.</p>}
    {page==='confirm-email'&&<p>Nhấn xác nhận để kích hoạt tài khoản của bạn.</p>}
    {page==='forgot-password'&&<p>Nhập email đã đăng ký để nhận hướng dẫn đặt lại mật khẩu.</p>}
    <form onSubmit={event=>void submit(event)}><fieldset disabled={busy||((page==='confirm-email'||page==='reset-password')&&!!message)}>
      {page==='signup'&&<label>Tên hiển thị<input value={name} onChange={e=>setName(e.target.value)} required maxLength={80} autoComplete="nickname"/></label>}
      <label>Email<input type="email" value={email} onChange={e=>setEmail(e.target.value)} required maxLength={254} autoComplete="email" readOnly={page==='confirm-email'||page==='reset-password'}/></label>
      {passwordPage&&<><label>Mật khẩu<div className="auth-password"><input type={show?'text':'password'} value={password} onChange={e=>setPassword(e.target.value)} required minLength={page==='login'?1:10} maxLength={128} autoComplete={page==='login'?'current-password':'new-password'}/><button type="button" onClick={()=>setShow(x=>!x)} aria-label={show?'Ẩn mật khẩu':'Hiện mật khẩu'}>{show?'Ẩn':'Hiện'}</button></div></label>{page!=='login'&&<><p className="auth-hint">Ít nhất 10 ký tự, có chữ hoa, chữ thường, số và ký tự đặc biệt.</p><label>Nhập lại mật khẩu<input type={show?'text':'password'} value={confirm} onChange={e=>setConfirm(e.target.value)} required minLength={10} maxLength={128} autoComplete="new-password"/></label></>}</>}
      {page==='login'&&<div className="auth-options"><label><input type="checkbox" checked={remember} onChange={e=>setRemember(e.target.checked)}/>Ghi nhớ đăng nhập</label><Link to="/forgot-password">Quên mật khẩu?</Link></div>}
      {error&&<p role="alert" className="auth-error">{error}</p>}{message&&<p role="status" className="auth-message">{message}</p>}
      <button type="submit" className="auth-submit btn btn--primary">{busy?'Đang xử lý…':page==='login'?'Đăng nhập':page==='signup'?'Tạo tài khoản':page==='check-email'?'Gửi lại email xác nhận':page==='confirm-email'?'Xác nhận email':page==='reset-password'?'Lưu mật khẩu mới':'Gửi hướng dẫn'}</button>
    </fieldset></form>
    {page==='signup'?<p className="auth-switch">Đã có tài khoản? <Link to="/login">Đăng nhập</Link></p>:<p className="auth-switch">{page==='login'?<>Chưa có tài khoản? <Link to="/signup">Đăng ký</Link></>:<Link to="/login">Quay lại đăng nhập</Link>}</p>}
    {page==='login'&&<Link className="auth-resend" to="/check-email">Gửi lại email xác nhận</Link>}
    </section></div><footer className="auth-footer">© {new Date().getFullYear()} OhlaJapa · Học tiếng Nhật mỗi ngày</footer></main>
}
