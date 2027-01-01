import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FEATURES, PLANS } from '../../constants/plans';

export default function Pricing() {
  const { t } = useTranslation();
  const p = (key, options) => t(`home.plans.${key}`, options);
  const feature = (f) => `${p(`features.${f.id}`)}${f.available ? '' : ` (${p('soon')})`}`;

  return (
    <section id="pricing" className="zy-section">
      <div className="zy-container">
        <div className="zy-section-head">
          <h2 className="zy-display zy-section-title">{p('title')}</h2>
          <p>{p('note')}</p>
        </div>

        <div className="zy-plans">
          {PLANS.map((plan, i) => (
            <article key={plan.id} className={`zy-price-card ${plan.recommended ? 'dark' : 'light'}`}>
              <h3 className="zy-price-label">{p(`${plan.id}.name`)}{plan.recommended && ` · ${p('recommended')}`}</h3>
              <div className="zy-display zy-price">{p('price', { n: plan.price })}</div>
              <p>{p(`${plan.id}.for`)}</p>
              <ul className="zy-price-list">
                {FEATURES.filter((f) => f.from === i).map((f) => <li key={f.id}>{feature(f)}</li>)}
              </ul>
              {i > 0 && <p>{p('plus', { plan: p(`${PLANS[i - 1].id}.name`) })}</p>}
              <Link to="/register" state={{ role: 'salon' }} className="zy-btn" style={{ padding: '13px 24px', background: 'var(--zy-copper)', color: '#fff' }}>
                {p('register')}
              </Link>
            </article>
          ))}
        </div>

        <p className="zy-trial"><Link to="/salons">{p('claim')}</Link></p>

        <div style={{ overflowX: 'auto' }}>
          <table className="zy-compare">
            <thead>
              <tr><th scope="col">{p('feature')}</th>{PLANS.map((x) => <th scope="col" key={x.id}>{p(`${x.id}.name`)}</th>)}</tr>
            </thead>
            <tbody>
              {FEATURES.map((f) => (
                <tr key={f.id}>
                  <th scope="row">{p(`features.${f.id}`)}</th>
                  {PLANS.map((x, i) => <td key={x.id}>{i < f.from ? '—' : f.available ? p('included') : p('soon')}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}
