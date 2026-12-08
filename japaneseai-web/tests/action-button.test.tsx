import { cleanup,fireEvent,render,screen } from '@testing-library/react'
import { afterEach,expect,it,vi } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import ActionButton,{ActionLink} from '../src/components/ActionButton'
afterEach(cleanup)
it('preserves the accessible label, handler and decorative icon semantics',()=>{
 const click=vi.fn();render(<ActionButton icon="save" onClick={click}>Save</ActionButton>);const button=screen.getByRole('button',{name:'Save'});expect(button.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');fireEvent.click(button);expect(click).toHaveBeenCalledTimes(1)
})
it('uses native form submit semantics and prevents pending double submissions',()=>{
 const submit=vi.fn(e=>e.preventDefault());const view=render(<form onSubmit={submit}><ActionButton icon="save">Save</ActionButton></form>);fireEvent.click(screen.getByRole('button'));expect(submit).toHaveBeenCalledTimes(1);view.rerender(<form onSubmit={submit}><ActionButton icon="save" pending>Save</ActionButton></form>);expect((screen.getByRole('button') as HTMLButtonElement).disabled).toBe(true);expect(screen.getByRole('button').getAttribute('aria-busy')).toBe('true');fireEvent.click(screen.getByRole('button'));expect(submit).toHaveBeenCalledTimes(1)
})
it('keeps navigation as a link and forwards href and labels',()=>{
 render(<MemoryRouter><ActionLink icon="next" to="/quiz" aria-label="Continue quiz">Continue</ActionLink></MemoryRouter>);expect(screen.getByRole('link',{name:'Continue quiz'}).getAttribute('href')).toBe('/quiz')
})
