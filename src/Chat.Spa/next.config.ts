import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // We run Next.js as a server (docker-compose) to support dynamic routes like /rooms/:roomId.
};

export default nextConfig;
