export default {
  '/support/**': {
    target: 'http://127.0.0.1:5080',
    ws: true,
    rewrite: path => path.replace(/^\/support/, ''),
  },
  '/ai-service/**': {
    target: 'http://127.0.0.1:5081',
    rewrite: path => path.replace(/^\/ai-service/, ''),
  },
};
