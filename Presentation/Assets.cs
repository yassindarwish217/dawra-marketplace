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
            const busy = document.activeElement && document.activeElement.matches('input, textarea, select') || document.querySelector('.reject[open]');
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
            if (event.target.matches('.quick-add, .qty-step, .stock, .switch')) sessionStorage.setItem(key, location.pathname + '|' + window.scrollY);
          });
        })();
        // The Save button of a stock box shows only when its number was changed.
        document.querySelectorAll('form.stock').forEach((form) => {
          const input = form.elements.units;
          const update = () => form.classList.toggle('same', input.value === input.defaultValue);
          input.addEventListener('input', update);
          update();
        });
        // A chosen photo is cut to its shape and made small here, and shown before it is saved.
        // Drawing it again also leaves out where and when it was taken.
        document.querySelectorAll('.picker input').forEach((input) => {
          input.addEventListener('change', async () => {
            const file = input.files[0];
            if (!file) return;
            const picker = input.closest('.picker');
            let photo;
            try { photo = await createImageBitmap(file); } catch { return; }
            const canvas = document.createElement('canvas');
            const [width, height] = [Number(input.dataset.width), Number(input.dataset.height)];
            const scale = Math.max(width / photo.width, height / photo.height);
            const [across, down] = [width / scale, height / scale];
            canvas.width = width;
            canvas.height = height;
            canvas.className = picker.querySelector('.photo').className;
            const brush = canvas.getContext('2d');
            brush.fillStyle = '#fff';
            brush.fillRect(0, 0, width, height);
            brush.drawImage(photo, (photo.width - across) / 2, (photo.height - down) / 2, across, down, 0, 0, width, height);
            canvas.toBlob((small) => {
              const files = new DataTransfer();
              files.items.add(new File([small], 'photo.jpg', { type: 'image/jpeg' }));
              input.files = files.files;
              picker.querySelector('.photo').replaceWith(canvas);
              picker.classList.add('chosen');
            }, 'image/jpeg', 0.86);
          });
        });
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
