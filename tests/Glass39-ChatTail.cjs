async function measureTail(scroll) {
  const list = document.querySelector('#view-chat.active #messageList');
  if (scroll) list.scrollTop = list.scrollHeight;
  await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
  const row = Array.from(list.querySelectorAll('.msg-row')).at(-1);
  const bubble = row.querySelector('.msg-bubble').getBoundingClientRect();
  const card = document.querySelector('#view-chat .composer-card').getBoundingClientRect();
  return {
    bot: row.classList.contains('bot'), bubbleHeight: bubble.height, gap: card.top - bubble.bottom,
    maxScroll: list.scrollHeight - list.clientHeight, scrollTop: list.scrollTop, cardHeight: card.height,
    inset: parseFloat(list.style.getPropertyValue('--composer-inset'))
  };
}

module.exports = async ({ ev, call, wait, check, shot, errors }) => {
  async function checkTail(label, scroll = true) {
    const tail = await ev(`(${measureTail})(${scroll})`);
    check(tail.bot && tail.bubbleHeight > 0 && tail.maxScroll > 0 && Math.abs(tail.scrollTop - tail.maxScroll) <= 1 && tail.gap >= 8,
      label + ' last bot bubble clears composer at max scroll: ' + JSON.stringify(tail));
    return tail;
  }

  await ev("WhaleWorkbench.run({action:'view',value:'chat'});WhaleScenery.choose('day')");
  await wait("Array.from(document.querySelectorAll('#view-chat.active #messageList .msg-row')).at(-1)?.matches('.bot')", 'isolated chat ends with a bot bubble');
  const initial = await checkTail('normal');
  const priorErrors = await ev('WhaleEffects.errors');
  check(!priorErrors.length && !errors.length, 'clean WebView before growing composer: ' + JSON.stringify([...priorErrors, ...errors]));
  await ev('draftInput.focus()');
  await call('Input.insertText', {text:'走到海边，\n听了一会儿潮声。\n天快黑了，\n我们明天再来。'});
  await wait("draftInput.value.split('\\n').length===4", 'four lines typed into draft');
  // The desktop textarea is fixed-height. Size the test field to its actual four lines when needed.
  const sizedByFixture = await ev(`(() => {
    if (composerDock.offsetHeight > ${initial.inset}) return false;
    draftInput.style.height = draftInput.scrollHeight + 'px';
    return true;
  })()`);
  await wait(`composerDock.offsetHeight > ${initial.inset} && parseFloat(messageList.style.getPropertyValue('--composer-inset')) === composerDock.offsetHeight`, 'ResizeObserver published taller dock');
  const expanded = await checkTail('four-line');
  check(expanded.cardHeight > initial.cardHeight, 'composer grew; fixture sized textarea: ' + sizedByFixture);
  const notifications = await ev('WhaleEffects.errors');
  check(notifications.length <= 1 && notifications.every(value => value === 'ResizeObserver loop completed with undelivered notifications.'),
    'resize notifications: ' + JSON.stringify(notifications));
  const settled = await checkTail('settled', false);
  check(settled.cardHeight === expanded.cardHeight && settled.inset === expanded.inset && settled.gap === expanded.gap, 'card, inset and gap stay stable for two more frames');
  const archivePadding = await ev("['booksContent','growthContent'].map(id=>getComputedStyle(document.getElementById(id)).paddingBottom)");
  check(archivePadding.every(value => value === '48px'), 'books and growth bottom padding: ' + archivePadding.join(', '));
  await shot('11-chat-tail-clear');
  const finalErrors = await ev('WhaleEffects.errors');
  check(finalErrors.length === notifications.length && !errors.length, 'no further error events: ' + JSON.stringify([...finalErrors.slice(notifications.length), ...errors]));
  return { initial, expanded, settled, sizedByFixture, archivePadding, notifications };
};
