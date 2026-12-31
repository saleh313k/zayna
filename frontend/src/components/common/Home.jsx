// Landing page. Each section lives in components/home/.
import Navbar from './Navbar';
import Hero from '../home/Hero';
import ProofBand from '../home/ProofBand';
import Features from '../home/Features';
import SalonShowcase from '../home/SalonShowcase';
import HowItWorks from '../home/HowItWorks';
import DualCta from '../home/DualCta';
import Pricing from '../home/Pricing';
import { SectionDivider } from '../home/ui';
import '../home/landing.css';

export default function ZaynaLanding() {
  return (
    <div className="zy-page">
      <Navbar />
      <main>
        <Hero />
        <ProofBand />
        <SectionDivider />
        <Features />
        <SalonShowcase />
        <SectionDivider />
        <HowItWorks />
        <SectionDivider />
        <DualCta />
        <SectionDivider />
        <Pricing />
      </main>
    </div>
  );
}