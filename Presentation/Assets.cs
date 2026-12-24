namespace Marketplace;

public static class Assets
{
    public const string Script = """
        // The result message belongs to one action: a refresh or a live reload must not show it again.
        (() => {
          const url = new URL(location.href);
          if (!url.searchParams.has('result')) return;
          url.searchParams.delete('result');
          url.searchParams.delete('about');
          history.replaceState(null, '', url);
        })();
        // Live updates: pages that show orders reload when one of those orders changes,
        // unless the person is typing; then a banner offers the refresh instead.
        (() => {
          const source = document.body.dataset.live;
          if (!source || !window.EventSource) return;
          let seen = null;
          const connect = () => {
            const events = new EventSource(source);
            events.onmessage = changed;
            // The browser stops trying when the server answers with an error or is restarting, so start again.
            events.onerror = () => {
              if (events.readyState !== EventSource.CLOSED) return;
              setTimeout(connect, 5000);
            };
          };
          const changed = (message) => {
            if (seen === null) { seen = message.data; return; }
            if (message.data === seen) return;
            seen = message.data;
            const busy = document.activeElement && document.activeElement.matches('input, textarea, select');
            if (!busy) { location.reload(); return; }
            if (document.querySelector('.live-banner')) return;
            const banner = document.createElement('div');
            banner.className = 'live-banner';
            banner.setAttribute('role', 'status');
            const text = document.createElement('span');
            text.textContent = document.body.dataset.liveText;
            banner.append(text);
            const button = document.createElement('button');
            button.type = 'button';
            button.textContent = document.body.dataset.liveButton;
            button.addEventListener('click', () => location.reload());
            banner.append(button);
            document.body.append(banner);
          };
          connect();
        })();
        // Adding a dish or changing a quantity loads the page again: stay at the same place on it.
        (() => {
          const key = 'dawra.scroll';
          const saved = sessionStorage.getItem(key);
          sessionStorage.removeItem(key);
          const [path, top] = (saved || '').split('|');
          if (path === location.pathname) window.scrollTo({ top: Number(top), behavior: 'instant' });
          document.addEventListener('submit', (event) => {
            if (event.target.matches('.quick-add, .qty-step')) sessionStorage.setItem(key, location.pathname + '|' + window.scrollY);
          });
        })();
        // Open menus close with Escape or a click elsewhere.
        (() => {
          const menus = () => document.querySelectorAll('details.corner-menu[open], details.filters[open]');
          document.addEventListener('click', (event) => menus().forEach((menu) => { if (!menu.contains(event.target)) menu.open = false; }));
          document.addEventListener('keydown', (event) => {
            if (event.key !== 'Escape') return;
            menus().forEach((menu) => { menu.open = false; menu.querySelector('summary').focus(); });
          });
        })();
        document.addEventListener('submit', (event) => {
          const message = event.target.dataset.confirm;
          if (message && !window.confirm(message)) event.preventDefault();
          if (event.defaultPrevented) return;
          const form = event.target;
          if (form.getAttribute('aria-busy') === 'true') {
            event.preventDefault();
            return;
          }
          form.setAttribute('aria-busy', 'true');
          document.querySelector('.progress').hidden = false;
        });
        window.addEventListener('pageshow', () => {
          document.querySelector('.progress').hidden = true;
          document.querySelectorAll('form[aria-busy]').forEach(form => form.removeAttribute('aria-busy'));
        });
        """;
}
