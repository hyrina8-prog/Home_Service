document.addEventListener('DOMContentLoaded', () => {
  // Keep the mobile menu accessible and close it after selecting a link.
  document.querySelectorAll('.main-nav a').forEach(link => {
    link.addEventListener('click', () => document.querySelector('.main-nav')?.classList.remove('open'));
  });
  // Add a small visual confirmation to demo-only add-to-cart forms.
  document.querySelectorAll('form[data-confirm]').forEach(form => {
    form.addEventListener('submit', event => {
      if (!confirm(form.dataset.confirm)) event.preventDefault();
    });
  });
});
