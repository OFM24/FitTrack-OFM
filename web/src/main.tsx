import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { api, crearCliente, sesionAbierta, type Yo } from './servidor';
import { atenderVuelta } from './sesion';
import './estilos.css';

const yo = await api<Yo>('GET', '/sesion').catch(() => null); // Sin sesión se ofrece entrar.
sesionAbierta(yo !== null);
const mensaje = atenderVuelta(yo !== null);
createRoot(document.getElementById('app')!).render(
  <StrictMode>
    <App cliente={crearCliente()} inicial={yo} mensaje={mensaje} />
  </StrictMode>
);
