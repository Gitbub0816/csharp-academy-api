# CSharpCompilerApi

Deploy this folder as a Docker web service on Render, Railway, or Fly.io.

After it is live, copy the service URL and update `COMPILER_PROXY_URL` in `index.html` to:

```js
const COMPILER_PROXY_URL = 'https://YOUR-SERVICE.onrender.com/api/compile';
```

The frontend sends `{ "code": "..." }` and receives `{ stdout, stderr, compile, engine }`.
