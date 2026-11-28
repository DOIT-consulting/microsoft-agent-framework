import React from 'react';
import ReactDOM from 'react-dom/client';
import Layout from './Layout';
import App from './App';
import Header from './Header';

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <Layout>
      <Header />
      <App />
    </Layout>
  </React.StrictMode>
);
